// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.RequestPasswordReset;
using Authora.Core.Application.Email;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Registration.Request;

/// <summary>
///     Handles a self-registration in the background, after <see cref="RequestRegistrationService"/> queued it: stores
///     the request and sends the link to confirm it, or, if a User has the address already, sends the notice that an
///     account exists instead and stores nothing.
/// </summary>
/// <remarks>
///     Each address gets at most <see cref="RegistrationOptions.MaxEmailsPerHour"/> registration emails per hour,
///     counted under a lock on the address. Nothing is audited here, only logged: anyone can send registrations, and the
///     audit log keeps its events.
/// </remarks>
/// <param name="registrationPolicyRepository">Tells whether registration is still on.</param>
/// <param name="requestRepository">Stores the request and counts the emails.</param>
/// <param name="userRepository">Finds a User with the address.</param>
/// <param name="signInPolicyRepository">Tells whether the notice links to the "Forgot password?" page.</param>
/// <param name="requestPasswordResetService">Tells whether the "Forgot password?" page is available.</param>
/// <param name="secretGenerator">Generates the token of the link.</param>
/// <param name="secretHasher">Hashes the token.</param>
/// <param name="emailSender">Sends the email.</param>
/// <param name="emailComposer">Builds the email.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="options">The registration settings.</param>
/// <param name="oauthOptions">The Issuer the links are built from.</param>
/// <param name="logger">The Logger to record the request.</param>
public sealed class ProcessRegistrationRequestService(
    IRegistrationPolicyRepository registrationPolicyRepository,
    IPendingRegistrationRepository requestRepository,
    IUserRepository userRepository,
    ISignInPolicyRepository signInPolicyRepository,
    RequestPasswordResetService requestPasswordResetService,
    ISecretGenerator secretGenerator,
    ISecretHasher secretHasher,
    IEmailSender emailSender,
    EmailComposer emailComposer,
    TimeProvider timeProvider,
    IOptions<RegistrationOptions> options,
    IOptions<OAuthOptions> oauthOptions,
    ILogger<ProcessRegistrationRequestService> logger)
{
    /// <summary>
    ///     Stores the request and sends the link, or sends the notice that an account exists.
    /// </summary>
    /// <param name="queued">The queued request.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the processing.</param>
    /// <returns>A Task that completes once the mail server accepted the email, or once it is clear that none is sent.</returns>
    public async Task ExecuteAsync(QueuedRegistrationRequest queued, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(queued);

        // Turned off while the request waited in the queue.
        if (!(await registrationPolicyRepository.GetCurrent(cancellationToken)).Enabled || !emailSender.IsEnabled)
        {
            logger.RegistrationNoLongerAvailable();

            return;
        }

        var settings = options.Value;
        var issuer = oauthOptions.Value.Issuer;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var token = secretGenerator.Generate();
        PendingRegistration request;

        try
        {
            request = PendingRegistration.Create(
                secretHasher.Hash(token),
                queued.Email,
                queued.FirstName,
                queued.LastName,
                queued.ReturnUrl,
                now,
                settings.LinkLifetime,
                queued.Language);
        }
        catch (DomainValidationException)
        {
            // Checked before queuing, so this is only reached if the rules changed meanwhile.
            logger.RegistrationEmailNotSent("The input is not valid");

            return;
        }

        EmailMessage message;
        User? user;

        // Counting, the lookup and saving run one after another per address, so concurrent requests cannot exceed
        // the limit. The email is sent after the commit, so the lock is not held while the mail server answers.
        await using (var transaction = await requestRepository.BeginForEmailAsync(request.NormalizedEmail, cancellationToken))
        {
            var sentLastHour = await requestRepository.CountEmailsSentSince(
                request.NormalizedEmail,
                now - TimeSpan.FromHours(1),
                cancellationToken);

            if (sentLastHour >= settings.MaxEmailsPerHour)
            {
                logger.RegistrationEmailNotSent("Too many registration emails for the address in the last hour");

                return;
            }

            user = await userRepository.GetUserByNormalizedEmail(request.NormalizedEmail, cancellationToken);

            if (user is null)
            {
                requestRepository.AddRequest(request);
                message = await emailComposer.ComposeAsync(EmailContents.Registration(request, RegistrationLink.Create(issuer, token), settings.LinkLifetime), cancellationToken);
            }
            else
            {
                message = await emailComposer.ComposeAsync(
                    EmailContents.AlreadyRegistered(
                        user,
                        new Uri(issuer + RegistrationLink.SignInPath, UriKind.Absolute),
                        await OffersPasswordResetAsync(cancellationToken) ? new Uri(issuer + RegistrationLink.ForgotPasswordPath, UriKind.Absolute) : null,
                        request.Locale),
                    cancellationToken);
            }

            requestRepository.AddEmail(RegistrationEmail.Create(request.NormalizedEmail, now));

            await requestRepository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        try
        {
            await emailSender.SendAsync(message, cancellationToken);
        }
        catch (EmailDeliveryException)
        {
            // The SMTP sender logged the reason. A stored request expires unused.
            logger.RegistrationEmailNotSent("The email could not be sent");

            return;
        }

        if (user is null)
        {
            logger.RegistrationLinkSent(request.Id, request.ExpiresAt);
        }
        else
        {
            logger.AlreadyRegisteredNoticeSent(user.Id);
        }
    }

    private async Task<bool> OffersPasswordResetAsync(CancellationToken cancellationToken)
        => requestPasswordResetService.IsAvailable && (await signInPolicyRepository.GetCurrent(cancellationToken)).PasswordEnabled;
}
