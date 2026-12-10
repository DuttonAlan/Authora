// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.Lockout;
using Authora.Core.Application.Account.SecondFactors;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Users;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Account.ChangeEmail;

/// <summary>
///     The Service for a signed-in User to change their own Email, with which they sign in.
/// </summary>
/// <remarks>
///     <para>
///         The Email is the name the User signs in with, and a password reset link goes to it. Whoever controls it can
///         take over the account, so the change needs the current password, like a password change: a wrong one counts
///         as a failed sign-in attempt, so someone who took over a Session cannot guess it without locking the User
///         out. A User who does not sign in with a password needs a recent sign-in instead, with their second factor if they
///         have one.
///     </para>
///     <para>
///         The new address is not verified until the User opens the link sent to it. The old address gets a notice of
///         the change, so the owner notices if someone else made it. Sessions and tokens stay valid: the User is the
///         same, and open email links stop working by themselves, because they are bound to the address.
///     </para>
///     <para>
///         The link counts towards <see cref="EmailVerificationOptions.MaxEmailsPerHour"/> like one the User requests,
///         so repeated changes, e.g. of the case only, cannot flood a mailbox: beyond it, the Email is changed but no
///         link is sent.
///     </para>
/// </remarks>
/// <param name="userRepository">An Instance of a IUserRepository to change the User.</param>
/// <param name="sessionRepository">An Instance of a ISessionRepository to check the current Session.</param>
/// <param name="passwordHasher">The hasher to verify the current password.</param>
/// <param name="emailTokenRepository">The repository to count the verification links already sent.</param>
/// <param name="policyRepository">Tells whether Users sign in with a password.</param>
/// <param name="secondFactors">The second factors a User without a password must have completed.</param>
/// <param name="emailVerificationSender">Sends the link to confirm the new address.</param>
/// <param name="emailQueue">Sends the notice to the old address in the background.</param>
/// <param name="emailComposer">Builds the email.</param>
/// <param name="emailSender">Tells whether email delivery is configured.</param>
/// <param name="timeProvider">The TimeProvider for the lockout and the Session checks.</param>
/// <param name="lockout">Counts wrong attempts and locks the User out, separately for known browsers.</param>
/// <param name="options">The sign-in settings with the idle timeout.</param>
/// <param name="verificationOptions">The email verification settings with the limit of links per hour.</param>
/// <param name="auditLog">The audit log to record the change and failed attempts.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class ChangeEmailService(
    IUserRepository userRepository,
    ISessionRepository sessionRepository,
    IPasswordHasher passwordHasher,
    IEmailTokenRepository emailTokenRepository,
    ISignInPolicyRepository policyRepository,
    SecondFactorRegistry secondFactors,
    EmailVerificationSender emailVerificationSender,
    IEmailQueue emailQueue,
    EmailComposer emailComposer,
    IEmailSender emailSender,
    TimeProvider timeProvider,
    SignInLockout lockout,
    IOptions<SignInOptions> options,
    IOptions<EmailVerificationOptions> verificationOptions,
    IAuditLog auditLog,
    ILogger<ChangeEmailService> logger)
{
    /// <summary>
    ///     Checks the current password and sets the new Email.
    /// </summary>
    /// <param name="userId">Id of the signed-in User.</param>
    /// <param name="sessionId">Id of the Session the User changes the Email in.</param>
    /// <param name="request">The new Email and the current password.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>Whether the Email was changed and the link sent, or why not.</returns>
    /// <exception cref="DomainValidationException">Thrown when the new Email is not valid.</exception>
    /// <exception cref="ConflictException">Thrown when the User was changed by another request at the same time, or another User took the Email at the same time.</exception>
    public async Task<ChangeEmailResult> ExecuteAsync(
        Guid userId,
        Guid sessionId,
        ChangeEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.NewEmail);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var user = await userRepository.GetUserById(userId, cancellationToken);
        var session = await sessionRepository.GetSessionById(sessionId, cancellationToken);

        // Checked again, although the page only runs with a valid Session: it may have ended since.
        if (user is null
            || !user.CanSignIn
            || session is null
            || session.UserId != user.Id
            || session.SecurityStamp != user.SecurityStamp
            || !session.IsActive(now, options.Value.SessionIdleTimeout))
        {
            return ChangeEmailResult.SessionEnded;
        }

        if (await lockout.IsLockedOutAsync(user, now, cancellationToken))
        {
            logger.EmailChangeFailed(user.Id, "the User is locked out");
            await RecordFailureAsync(user.Id, session.Id, "The User is locked out", cancellationToken);

            return ChangeEmailResult.LockedOut;
        }

        if (user.PasswordHash is not { } passwordHash || !(await policyRepository.GetCurrent(cancellationToken)).PasswordEnabled)
        {
            if (now - session.AuthenticatedAt > options.Value.RecentAuthenticationWindow)
            {
                return ChangeEmailResult.SignInRequired;
            }

            if (!AuthenticationMethods.IsMultiFactor(session.AuthenticationMethods)
                && (await secondFactors.GetEnrolledAsync(user.Id, cancellationToken)).Count > 0)
            {
                return ChangeEmailResult.StepUpRequired;
            }
        }
        else if (string.IsNullOrEmpty(request.CurrentPassword)
            || passwordHasher.Verify(passwordHash, request.CurrentPassword) == PasswordVerification.Failed)
        {
            return await RecordWrongPasswordAsync(user.Id, session.Id, now, cancellationToken);
        }

        var oldEmail = user.Email;
        var normalizedEmail = User.Normalize(request.NewEmail);

        if (normalizedEmail == user.NormalizedEmail)
        {
            // Only the case changed, or nothing: the verification stays.
            if (request.NewEmail.Trim() == user.Email)
            {
                return ChangeEmailResult.Unchanged;
            }
        }
        else if (await userRepository.EmailExists(normalizedEmail, cancellationToken))
        {
            logger.EmailChangeFailed(user.Id, "the Email is used by another User");
            await RecordFailureAsync(user.Id, session.Id, "The Email is used by another User", cancellationToken);

            return ChangeEmailResult.EmailTaken;
        }

        user.SetEmail(request.NewEmail);

        auditLog.Record(AuditEntry.ForUser(
            AuditEventTypes.Account.EmailChanged,
            user.Id,
            user.IsEmailVerified ? $"Session {session.Id}" : $"Session {session.Id}. The new Email is not verified"));

        // Throws a ConflictException if the User was changed since it was loaded, or another User took the address in
        // the meantime (unique index).
        await userRepository.SaveChangesAsync(cancellationToken);

        logger.EmailChanged(user.Id, session.Id);

        var linkSent = await SendEmailsAsync(user, oldEmail, now, cancellationToken);

        return linkSent ? ChangeEmailResult.Changed : ChangeEmailResult.ChangedWithoutLink;
    }

    // Returns false if a link was due but held back by the limit per hour.
    private async Task<bool> SendEmailsAsync(User user, string oldEmail, DateTime now, CancellationToken cancellationToken)
    {
        if (!emailSender.IsEnabled)
        {
            return true;
        }

        var linkSent = true;

        if (!user.IsEmailVerified)
        {
            // The User asked for the change, so the link is sent even if links are not sent automatically, but no
            // more of them than the User may request. Links sent automatically or by an administrator count too.
            var sentLastHour = await emailTokenRepository.CountEmailTokensIssuedSince(
                user.Id,
                EmailTokenPurpose.EmailVerification,
                now - TimeSpan.FromHours(1),
                cancellationToken);

            if (sentLastHour >= verificationOptions.Value.MaxEmailsPerHour)
            {
                const string reason = "Too many verification links in the last hour";
                logger.EmailVerificationRequestNotSent(user.Id, reason);

                var notSent = AuditEntry.ForUser(AuditEventTypes.Account.EmailVerificationRequested, user.Id, reason);
                await auditLog.RecordNowAsync(notSent with { Outcome = AuditOutcome.Failed }, cancellationToken);

                linkSent = false;
            }
            else
            {
                var verification = await emailVerificationSender.PrepareAsync(user, cancellationToken);
                await emailVerificationSender.QueueAsync(user, verification, "the User changed their Email", cancellationToken);
            }
        }

        // Only if the address really changed; a change of case reaches the same mailbox.
        if (!string.Equals(User.Normalize(oldEmail), user.NormalizedEmail, StringComparison.Ordinal)
            && !emailQueue.TryEnqueue(await emailComposer.ComposeAsync(EmailContents.EmailChanged(user, oldEmail, now), cancellationToken)))
        {
            logger.EmailChangeNotificationNotQueued(user.Id);
        }

        return linkSent;
    }

    private async Task<ChangeEmailResult> RecordWrongPasswordAsync(
        Guid userId,
        Guid sessionId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var lockoutEndAt = await lockout.RecordFailureAsync(userId, now, cancellationToken);

        logger.EmailChangeFailed(userId, "wrong current password");
        await RecordFailureAsync(userId, sessionId, "Wrong current password", cancellationToken);

        if (await lockout.ReportLockoutAsync(userId, lockoutEndAt, now, cancellationToken))
        {
            return ChangeEmailResult.LockedOut;
        }

        return ChangeEmailResult.WrongPassword;
    }

    private Task RecordFailureAsync(Guid userId, Guid sessionId, string reason, CancellationToken cancellationToken)
    {
        var entry = AuditEntry.ForUser(AuditEventTypes.Account.EmailChanged, userId, $"{reason}, Session {sessionId}");

        return auditLog.RecordNowAsync(entry with { Outcome = AuditOutcome.Failed }, cancellationToken);
    }
}

/// <summary>
///     The new Email of a User and their current password to confirm the change.
/// </summary>
/// <param name="NewEmail">The new Email.</param>
/// <param name="CurrentPassword">The current password of the User, or null if they do not sign in with one.</param>
public sealed record ChangeEmailRequest(string NewEmail, string? CurrentPassword)
{
    /// <summary>
    ///     Returns a description without the password, so it is not written to logs by accident.
    /// </summary>
    /// <returns>A description of the request.</returns>
    public override string ToString() => "ChangeEmailRequest(***)";
}

/// <summary>
///     The outcome of <see cref="ChangeEmailService"/>.
/// </summary>
public enum ChangeEmailResult
{
    /// <summary>
    ///     The Email was changed. A new address is not verified until the User opens the link sent to it.
    /// </summary>
    Changed = 0,

    /// <summary>
    ///     The new Email is the current one.
    /// </summary>
    Unchanged = 1,

    /// <summary>
    ///     The current password was wrong. Counted as a failed sign-in attempt for the lockout.
    /// </summary>
    WrongPassword = 2,

    /// <summary>
    ///     The User is locked out after too many wrong passwords and has to wait until the lockout ends.
    /// </summary>
    LockedOut = 3,

    /// <summary>
    ///     The Session is no longer valid, e.g. because it was revoked or the User can no longer sign in.
    /// </summary>
    SessionEnded = 4,

    /// <summary>
    ///     The User does not sign in with a password and signed in too long ago; they sign in again first.
    /// </summary>
    SignInRequired = 5,

    /// <summary>
    ///     Another User has the new Email.
    /// </summary>
    EmailTaken = 6,

    /// <summary>
    ///     The Email was changed, but the link to confirm it was not sent, because the User got
    ///     <see cref="EmailVerificationOptions.MaxEmailsPerHour"/> links in the last hour. They request one later.
    /// </summary>
    ChangedWithoutLink = 7,

    /// <summary>
    ///     The User does not sign in with a password and has a second factor, which they complete first.
    /// </summary>
    StepUpRequired = 8
}
