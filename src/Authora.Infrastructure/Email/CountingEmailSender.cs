// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Email;
using Authora.Core.Telemetry;

namespace Authora.Infrastructure.Email;

/// <summary>
///     Counts the emails another <see cref="IEmailSender"/> sends or fails to send in <c>authora.email.sent</c>, by
///     their purpose. Neither the address nor the subject is recorded.
/// </summary>
/// <param name="inner">The sender that sends the emails.</param>
/// <param name="metrics">Counts the emails.</param>
public sealed class CountingEmailSender(IEmailSender inner, AuthoraMetrics metrics) : IEmailSender
{
    /// <inheritdoc/>
    public bool IsEnabled => inner.IsEnabled;

    /// <inheritdoc/>
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        try
        {
            await inner.SendAsync(message, cancellationToken);
        }
        catch (EmailDeliveryException)
        {
            metrics.EmailSent(message.Purpose, succeeded: false);

            throw;
        }

        metrics.EmailSent(message.Purpose, succeeded: true);
    }
}
