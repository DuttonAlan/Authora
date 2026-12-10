// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Email;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Registration.Update;

/// <summary>
///     The Service to change whether people can create their own account.
/// </summary>
/// <param name="policyRepository">The repository of the policy.</param>
/// <param name="emailSender">Tells whether email delivery is configured, which registration needs.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class UpdateRegistrationPolicyService(
    IRegistrationPolicyRepository policyRepository,
    IEmailSender emailSender,
    IAuditLog auditLog,
    ILogger<UpdateRegistrationPolicyService> logger)
{
    /// <summary>
    ///     Replaces the policy. It applies at once; links sent earlier stop working while registration is off.
    /// </summary>
    /// <param name="request">The new policy.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the policy is saved.</returns>
    /// <exception cref="DomainValidationException">Thrown when registration is to be turned on without email delivery.</exception>
    public async Task ExecuteAsync(UpdateRegistrationPolicyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var enabled = request.Enabled == true;

        // Registration proves the address with a link, so it cannot work without email.
        if (enabled && !emailSender.IsEnabled)
        {
            throw new DomainValidationException(
                $"Registration needs email delivery, which is not configured ('{EmailOptions.SectionName}:{nameof(EmailOptions.Host)}').",
                nameof(request.Enabled));
        }

        var policy = await policyRepository.GetForUpdate(cancellationToken);
        var before = policy.Describe();

        policy.Update(enabled, request.RequireApproval == true);

        var after = policy.Describe();

        if (string.Equals(before, after, StringComparison.Ordinal))
        {
            return;
        }

        auditLog.Record(AuditEntry.ForRegistrationPolicy(AuditEventTypes.Registration.PolicyUpdated, after));

        await policyRepository.SaveChangesAsync(cancellationToken);

        logger.RegistrationPolicyUpdated(after);
    }
}
