// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     A new secret of a webhook. Shown once: Authora cannot show it again.
/// </summary>
/// <param name="Secret" example="whsec_MfKQ9r8GKYqrTwjUPD8ILPZIo2LaLaSw">The secret, to verify the signatures of the messages.</param>
public sealed record WebhookSecretResponse(string Secret);
