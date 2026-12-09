// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.SecondFactors;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.SignInPolicies.Update;

/// <summary>
///     The Service to change how Users sign in.
/// </summary>
/// <param name="policyRepository">The repository of the policy.</param>
/// <param name="userRepository">The repository of the Users, for the caller and the lock.</param>
/// <param name="mfaRepository">Locks the caller's passkeys and linked accounts while they are checked.</param>
/// <param name="secondFactors">The second factors, to check that the caller keeps access.</param>
/// <param name="actorAccessor">The caller.</param>
/// <param name="emailSender">Tells whether codes can be sent by email.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class UpdateSignInPolicyService(
    ISignInPolicyRepository policyRepository,
    IUserRepository userRepository,
    IMfaRepository mfaRepository,
    SecondFactorRegistry secondFactors,
    IAuditActorAccessor actorAccessor,
    IEmailSender emailSender,
    IAuditLog auditLog,
    ILogger<UpdateSignInPolicyService> logger)
{
    /// <summary>
    ///     Replaces the policy. It applies to the next sign-in; existing Sessions stay.
    /// </summary>
    /// <param name="request">The new policy.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the policy is saved.</returns>
    /// <exception cref="DomainValidationException">Thrown when the settings cannot work.</exception>
    /// <exception cref="ConflictException">Thrown when the caller could not sign in anymore.</exception>
    public async Task ExecuteAsync(UpdateSignInPolicyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Also held while an identity provider is disabled or deleted, so the last way to sign in cannot disappear.
        await using var transaction = await userRepository.BeginPrivilegeChangeAsync(cancellationToken);

        // The caller's own removal of a passkey or linked account holds only this lock and checks the policy under it,
        // so with it both checks see the other's change and the caller cannot lock themselves out. Joins the transaction.
        if (actorAccessor.Current.UserId is { } lockedCallerId)
        {
            await using var callerLock = await mfaRepository.BeginMfaChangeAsync(lockedCallerId, cancellationToken);
        }

        var policy = await policyRepository.GetForUpdate(cancellationToken);
        var before = policy.Describe();

        request.ApplyTo(policy);

        var after = policy.Describe();

        if (string.Equals(before, after, StringComparison.Ordinal))
        {
            return;
        }

        await EnsureUsableAsync(policy, cancellationToken);

        if (actorAccessor.Current.UserId is { } callerId)
        {
            await EnsureCallerCanSignInAsync(callerId, policy, cancellationToken);
        }

        auditLog.Record(AuditEntry.ForSignInPolicy(AuditEventTypes.SignInPolicy.Updated, after));

        await policyRepository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.SignInPolicyUpdated(after);
    }

    private async Task EnsureUsableAsync(SignInPolicy policy, CancellationToken cancellationToken)
    {
        if ((policy.EmailCodeEnabled || policy.EmailCodeAfterPassword) && !emailSender.IsEnabled)
        {
            throw new DomainValidationException(
                $"Codes by email need email delivery, which is not configured ('{EmailOptions.SectionName}:{nameof(EmailOptions.Host)}').");
        }

        var hasProvider = await policyRepository.HasEnabledProvider(cancellationToken: cancellationToken);

        if (!policy.HasOwnMethod && !hasProvider)
        {
            throw new DomainValidationException("Keep at least one way to sign in, or enable an identity provider first.");
        }

        // Without passwords, new Users and those who lost their passkey need a setup link.
        if (!policy.PasswordEnabled && !emailSender.IsEnabled && !hasProvider)
        {
            throw new DomainValidationException(
                $"Turning off passwords needs email delivery, so Users can get setup links ('{EmailOptions.SectionName}:{nameof(EmailOptions.Host)}').");
        }
    }

    private async Task EnsureCallerCanSignInAsync(Guid callerId, SignInPolicy policy, CancellationToken cancellationToken)
    {
        if (!await policyRepository.CanUserSignIn(callerId, policy, emailSender.IsEnabled, cancellationToken: cancellationToken))
        {
            throw new ConflictException(
                "You could not sign in yourself with these settings. First set up a way that stays on: verify your email address, link an account, or turn on passkey sign-in and sign in with your passkey once.");
        }

        // The code would go to an address nobody confirmed, e.g. that of the bootstrap administrator.
        if (policy.EmailCodeAfterPassword
            && await userRepository.GetUserById(callerId, cancellationToken) is { IsEmailVerified: false }
            && (await secondFactors.GetEnrolledAsync(callerId, cancellationToken)).Count == 0)
        {
            throw new ConflictException(
                "You might not get the codes yourself, because your email address is not verified. Verify it or set up a second factor first.");
        }
    }
}
