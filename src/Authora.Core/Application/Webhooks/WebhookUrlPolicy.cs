// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     Checks the URL of a webhook against the settings.
/// </summary>
public static class WebhookUrlPolicy
{
    /// <summary>
    ///     Ensures that plain HTTP is only used where <see cref="WebhookOptions.AllowHttp"/> allows it.
    /// </summary>
    /// <param name="url">The URL, already validated as absolute.</param>
    /// <param name="allowHttp">Whether plain HTTP is allowed.</param>
    /// <exception cref="DomainValidationException">Thrown when the URL uses HTTP and that is not allowed.</exception>
    public static void EnsureAllowed(string url, bool allowHttp)
    {
        if (!allowHttp && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp)
        {
            throw new DomainValidationException("URL must use https. Plain HTTP is only allowed in development.", "url");
        }
    }
}
