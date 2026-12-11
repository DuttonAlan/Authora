// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.SignIn;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Email;
using Authora.Core.Application.Users.SetPassword;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Registration.Confirm;

/// <summary>
///     The Service for a person who opened the link of their self-registration: creates the User, with a password if
///     the sign-in policy uses passwords, and signs them in, or leaves the User waiting for approval.
/// </summary>
/// <remarks>
///     The link only ever went to the address, so using it verifies the Email. Creating the User holds a lock on the
///     address, so two links for the same address create one User at most; the first one used removes the others.
/// </remarks>
/// <param name="requestRepository">The repository of the registrations.</param>
/// <param name="registrationPolicyRepository">Tells whether new accounts wait for approval.</param>
/// <param name="signInPolicyRepository">Tells whether Users sign in with a password.</param>
/// <param name="userRepository">Creates the User.</param>
/// <param name="passwordHasher">The hasher for the password.</param>
/// <param name="secretHasher">Hashes the token of the link.</param>
/// <param name="completer">Signs the new User in.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="actorAccessor">The IP address of the request, for the audit event.</param>
/// <param name="auditLog">The audit log to record the new User.</param>
/// <param name="logger">The Logger to record the registration.</param>
public sealed class ConfirmRegistrationService(
    IPendingRegistrationRepository requestRepository,
    IRegistrationPolicyRepository registrationPolicyRepository,
    ISignInPolicyRepository signInPolicyRepository,
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    ISecretHasher secretHasher,
    FirstStepCompleter completer,
    TimeProvider timeProvider,
    IAuditActorAccessor actorAccessor,
    IAuditLog auditLog,
    ILogger<ConfirmRegistrationService> logger)
{
    /// <summary>
    ///     Gets the registration of a link that still works, without using it up, so the page can show the form only
    ///     then.
    /// </summary>
    /// <param name="token">The one-time token from the link.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The registration, or null if the link does not work.</returns>
    public async Task<PendingRegistration?> GetPendingAsync(string? token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(token) || token.Length > EmailTokenRedeemer.MaxTokenLength)
        {
            return null;
        }

        var request = await requestRepository.FindByTokenHash(secretHasher.Hash(token), cancellationToken);

        return request is null || request.IsExpired(timeProvider.GetUtcNow().UtcDateTime) ? null : request;
    }

    /// <summary>
    ///     Uses up the link and creates the User.
    /// </summary>
    /// <param name="token">The one-time token from the link.</param>
    /// <param name="password">The chosen password if the sign-in policy uses passwords, otherwise null.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="DomainValidationException">Thrown when a password is needed and does not follow the <see cref="PasswordPolicy"/>, or is given although passwords are off. The link is not used up then.</exception>
    public async Task<ConfirmRegistrationResult> ExecuteAsync(
        string? token,
        string? password,
        CancellationToken cancellationToken = default)
    {
        var withPassword = (await signInPolicyRepository.GetCurrent(cancellationToken)).PasswordEnabled;

        // Checked first, so a refused password does not use up the link.
        if (withPassword)
        {
            PasswordPolicy.ThrowIfInvalid(password);
        }
        else if (password is not null)
        {
            throw new DomainValidationException("Sign-in with a password is turned off.", nameof(password));
        }

        var pending = await GetPendingAsync(token, cancellationToken);

        if (pending is null)
        {
            logger.RegistrationRejected("Unknown, expired or used link");

            return ConfirmRegistrationResult.InvalidLink;
        }

        // Hashed before the lock is taken, so others for the same address do not wait for it.
        var passwordHash = withPassword ? passwordHasher.Hash(password!) : null;
        var requireApproval = (await registrationPolicyRepository.GetCurrent(cancellationToken)).RequireApproval;

        await using var transaction = await requestRepository.BeginForEmailAsync(pending.NormalizedEmail, cancellationToken);

        // Read again under the lock: a confirmation of another link for the address may have removed it.
        var request = await requestRepository.FindByTokenHash(pending.TokenHash, cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (request is null || request.IsExpired(now))
        {
            logger.RegistrationRejected("Unknown, expired or used link");

            return ConfirmRegistrationResult.InvalidLink;
        }

        if (await userRepository.EmailExists(request.NormalizedEmail, cancellationToken))
        {
            await requestRepository.DeleteRequestsForEmail(request.NormalizedEmail, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            logger.RegistrationRejected("A User has the Email already");

            return new ConfirmRegistrationResult(ConfirmRegistrationStatus.AlreadyRegistered);
        }

        var user = User.Register(request.Email, request.FirstName, request.LastName, passwordHash);

        // The language of the registration page, so later emails, e.g. the approval, are written in it too.
        user.SetLocale(request.Locale);

        user.MarkEmailVerified(now);

        if (requireApproval)
        {
            user.RequireApproval();
        }

        var details = (requireApproval ? "Waiting for approval" : "Active") + (passwordHash is null ? ", without a password" : ", with a password");

        // The new User acts on their own behalf.
        auditLog.Record(AuditEntry.ForUser(AuditEventTypes.Users.Registered, user.Id, details) with
        {
            Actor = actorAccessor.Current with { UserId = user.Id }
        });

        await requestRepository.DeleteRequestsForEmail(request.NormalizedEmail, cancellationToken);
        await userRepository.CreateUser(user, cancellationToken);

        if (requireApproval)
        {
            await transaction.CommitAsync(cancellationToken);
            logger.UserRegistered(user.Id, pendingApproval: true);

            return new ConfirmRegistrationResult(ConfirmRegistrationStatus.PendingApproval);
        }

        // The link proved the mailbox like a code sent by email. A second step or its setup follows as for any sign-in.
        var signIn = await completer.CompleteAsync(user, [AuthenticationMethods.EmailCode], "registration link", cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        logger.UserRegistered(user.Id, pendingApproval: false);

        return new ConfirmRegistrationResult(ConfirmRegistrationStatus.Created, signIn, request.ReturnUrl);
    }
}
