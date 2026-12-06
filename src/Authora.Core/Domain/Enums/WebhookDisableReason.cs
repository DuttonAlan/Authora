// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     Why a webhook is disabled.
/// </summary>
public enum WebhookDisableReason
{
    /// <summary>
    ///     An administrator disabled the webhook.
    /// </summary>
    Manual,

    /// <summary>
    ///     The receiver answered <c>410 Gone</c>, so Authora stopped sending to it.
    /// </summary>
    Gone,

    /// <summary>
    ///     Too many consecutive deliveries were given up.
    /// </summary>
    TooManyFailures
}
