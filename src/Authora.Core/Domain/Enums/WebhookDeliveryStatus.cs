// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     The state of a delivery of an audit event to a webhook.
/// </summary>
public enum WebhookDeliveryStatus
{
    /// <summary>
    ///     Not delivered yet; it is sent when it is due.
    /// </summary>
    Pending,

    /// <summary>
    ///     The receiver answered with a 2xx status code.
    /// </summary>
    Delivered,

    /// <summary>
    ///     Not delivered, and Authora stopped trying.
    /// </summary>
    GivenUp
}
