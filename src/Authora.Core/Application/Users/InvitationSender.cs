// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Email;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Users;

/// <summary>
///     Prepares and sends the invitations with which new Users choose their password.
/// </summary>
/// <param name="emailTokenIssuer">Issues the one-time token of the link.</param>
/// <param name="emailSender">Sends the email.</param>
/// <param name="emailComposer">Builds the email.</param>
/// <param name="options">The settings with the lifetime of the link.</param>
/// <param name="oauthOptions">The Issuer the link is built from.</param>
/// <param name="auditLog">The audit log to record the invitation.</param>
/// <param name="logger">The Logger to record the invitation.</param>
/// <param name="policyRepository">The repository of the sign-in policy.</param>
public sealed class InvitationSender(
    EmailTokenIssuer emailTokenIssuer,
    IEmailSender emailSender,
    EmailComposer emailComposer,
    ISignInPolicyRepository policyRepository,
    IOptions<InvitationOptions> options,
    IOptions<OAuthOptions> oauthOptions,
    IAuditLog auditLog,
    ILogger<InvitationSender> logger)
{
    /// <summary>
    ///     Whether email delivery is configured, so invitations can be sent.
    /// </summary>
    public bool IsAvailable => emailSender.IsEnabled;

    /// <summary>
    ///     Issues a new token and builds the invitation. Earlier invitations of the User stop working.
    /// </summary>
    /// <remarks>
    ///     Joins the transaction of the caller, if there is one, and saves the pending changes of the request, so call it
    ///     after the User was saved.
    /// </remarks>
    /// <param name="user">The invited User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The email to send.</returns>
    public async Task<EmailMessage> PrepareAsync(User user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var issuer = oauthOptions.Value.Issuer;
        var lifetime = options.Value.LinkLifetime;
        var token = await emailTokenIssuer.IssueAsync(user, EmailTokenPurpose.Invitation, lifetime, cancellationToken);

        // A User who already used their account gets a link to set up another way to sign in, not to choose a password.
        var withPassword = user.IsInvitationPending && (await policyRepository.GetCurrent(cancellationToken)).PasswordEnabled;

        return await emailComposer.ComposeAsync(EmailContents.Invitation(user, InvitationLink.Create(issuer, token), lifetime, withPassword), cancellationToken);
    }

    /// <summary>
    ///     Sends a prepared invitation and records the outcome.
    /// </summary>
    /// <param name="user">The invited User.</param>
    /// <param name="message">The email from <see cref="PrepareAsync"/>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the mail server accepted the email.</returns>
    /// <exception cref="EmailDeliveryException">Thrown when the mail server could not be reached or rejected the email.</exception>
    public async Task SendAsync(User user, EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var entry = AuditEntry.ForUser(AuditEventTypes.Users.InvitationSent, user.Id);

        try
        {
            await emailSender.SendAsync(message, cancellationToken);
        }
        catch (EmailDeliveryException)
        {
            // The SMTP sender logged the reason.
            await auditLog.RecordNowAsync(entry with { Details = "The email could not be sent", Outcome = AuditOutcome.Failed }, cancellationToken);

            throw;
        }

        await auditLog.RecordNowAsync(entry, cancellationToken);

        logger.InvitationSent(user.Id);
    }

    /// <summary>
    ///     Like <see cref="SendAsync"/>, for changes that are already saved and must not fail with the mail server. An
    ///     administrator can send the invitation again.
    /// </summary>
    /// <param name="user">The invited User.</param>
    /// <param name="message">The email from <see cref="PrepareAsync"/>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>Whether the mail server accepted the email.</returns>
    public async Task<bool> TrySendAsync(User user, EmailMessage message, CancellationToken cancellationToken = default)
    {
        try
        {
            await SendAsync(user, message, cancellationToken);

            return true;
        }
        catch (EmailDeliveryException)
        {
            return false;
        }
    }
}
