// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     A created webhook with its secret, which is shown only now.
/// </summary>
/// <param name="Id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
/// <param name="Secret" example="whsec_MfKQ9r8GKYqrTwjUPD8ILPZIo2LaLaSw">The secret, to verify the signatures of the messages. Shown once.</param>
public sealed record CreatedWebhookResponse(Guid Id, string Secret);
