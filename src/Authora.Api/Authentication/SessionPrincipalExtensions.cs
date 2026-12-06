// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Claims;

namespace Authora.Api.Authentication;

/// <summary>
///     Reads the Ids from the principal created by <see cref="SessionAuthenticationHandler"/>. Only for pages that
///     require a Session.
/// </summary>
internal static class SessionPrincipalExtensions
{
    /// <summary>
    ///     Gets the Id of the signed-in User.
    /// </summary>
    /// <param name="principal">The principal of a Session.</param>
    /// <returns>Id of the User.</returns>
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        return Guid.Parse(principal.FindFirst(SessionClaimTypes.Subject)!.Value);
    }

    /// <summary>
    ///     Gets the Id of the Session of the browser.
    /// </summary>
    /// <param name="principal">The principal of a Session.</param>
    /// <returns>Id of the Session.</returns>
    public static Guid GetSessionId(this ClaimsPrincipal principal)
    {
        return Guid.Parse(principal.FindFirst(SessionClaimTypes.SessionId)!.Value);
    }
}
