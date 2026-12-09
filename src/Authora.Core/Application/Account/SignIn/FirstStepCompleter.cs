// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.Lockout;
using Authora.Core.Application.Account.SecondFactors;
using Authora.Core.Application.Audit;
using Authora.Core.Application.SignInPolicies;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Account.SignIn;

/// <summary>
///     Continues a sign-in after a code by email, a passkey or a setup link: asks for the second factor if the User has
///     one and it is still missing, or starts the Session.
/// </summary>
/// <param name="userRepository">The repository of the Users.</param>
/// <param name="sessionRepository">The repository of the Sessions.</param>
/// <param name="challengeRepository">The repository of the pending sign-ins.</param>
/// <param name="secondFactors">The second factors.</param>
/// <param name="secondStepPolicy">Whether the User must set up a second factor.</param>
/// <param name="lockout">Remembers the browser.</param>
/// <param name="secretGenerator">Generates the tokens.</param>
/// <param name="secretHasher">Hashes the tokens.</param>
/// <param name="timeProvider">The current time.</param>
/// <param name="options">The sign-in settings.</param>
/// <param name="auditLog">The audit log to record the sign-in.</param>
/// <param name="logger">The Logger to record the sign-in.</param>
public sealed class FirstStepCompleter(
    IUserRepository userRepository,
    ISessionRepository sessionRepository,
    ISignInChallengeRepository challengeRepository,
    SecondFactorRegistry secondFactors,
    SecondStepPolicy secondStepPolicy,
    SignInLockout lockout,
    ISecretGenerator secretGenerator,
    ISecretHasher secretHasher,
    TimeProvider timeProvider,
    IOptions<SignInOptions> options,
    IAuditLog auditLog,
    ILogger<FirstStepCompleter> logger)
{
    /// <summary>
    ///     Saves the changes of the User and continues the sign-in.
    /// </summary>
    /// <param name="user">The User, who proved the methods and can sign in.</param>
    /// <param name="methods">The completed methods.</param>
    /// <param name="description">How the User signed in, for the audit log.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A pending sign-in, or the new Session.</returns>
    /// <exception cref="Exceptions.ConflictException">Thrown when the User was changed since it was loaded.</exception>
    public async Task<SignInResult> CompleteAsync(
        User user,
        IReadOnlyList<string> methods,
        string description,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var isMultiFactor = AuthenticationMethods.IsMultiFactor(methods);

        if (!isMultiFactor && (await secondFactors.GetEnrolledAsync(user.Id, cancellationToken)).Count > 0)
        {
            return await StartPendingAsync(user, methods, description, now, cancellationToken);
        }

        user.RecordSuccessfulSignIn(now);
        await userRepository.SaveChangesAsync(cancellationToken);

        var sessionToken = secretGenerator.Generate();
        var session = Session.Create(user, secretHasher.Hash(sessionToken), methods, now, options.Value.SessionLifetime);

        auditLog.Record(AuditEntry.ForUser(
            AuditEventTypes.Account.SignIn,
            user.Id,
            $"Session {session.Id} ({session.AuthenticationMethod}), {description}"));

        await sessionRepository.CreateSession(session, cancellationToken);
        await lockout.RememberDeviceAsync(user.Id, now, cancellationToken);
        logger.SignedIn(user.Id, session.Id);

        var mustEnroll = !isMultiFactor && await secondStepPolicy.IsRequiredAsync(user.Id, cancellationToken);

        if (mustEnroll)
        {
            logger.SecondFactorEnrollmentRequired(user.Id);
        }

        return SignInResult.SignedIn(sessionToken, mustEnroll);
    }

    // Like after a correct password: the failed attempts are not reset until the second factor is complete.
    private async Task<SignInResult> StartPendingAsync(
        User user,
        IReadOnlyList<string> methods,
        string description,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await userRepository.SaveChangesAsync(cancellationToken);

        var challengeToken = secretGenerator.Generate();
        var challenge = SignInChallenge.Create(
            secretHasher.Hash(challengeToken),
            user,
            methods,
            now,
            options.Value.PendingSignInLifetime);

        auditLog.Record(AuditEntry.ForUser(
            AuditEventTypes.Account.SignInPending,
            user.Id,
            $"Pending sign-in {challenge.Id}, {description}"));

        await challengeRepository.CreateChallenge(challenge, cancellationToken);
        logger.SignInPending(user.Id, challenge.Id);

        return SignInResult.Pending(challengeToken);
    }
}
