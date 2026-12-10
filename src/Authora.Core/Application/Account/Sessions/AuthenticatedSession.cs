// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Account.Sessions;

/// <summary>
///     A valid Session and the User it belongs to.
/// </summary>
/// <param name="SessionId">Id of the Session.</param>
/// <param name="UserId">Id of the signed-in User.</param>
/// <param name="Email">Email of the User, shown e.g. on the consent screen.</param>
/// <param name="FirstName">First Name of the User.</param>
/// <param name="LastName">Last Name of the User.</param>
/// <param name="AuthenticatedAt">Point in time (UTC) when the User last authenticated in the Session: the sign-in or a later step-up.</param>
/// <param name="AuthenticationMethods">The authentication methods the User completed in the Session (RFC 8176), e.g. <c>pwd</c>.</param>
/// <param name="Locale">The language the User chose, e.g. <c>de</c>, or null.</param>
public sealed record AuthenticatedSession(
    Guid SessionId,
    Guid UserId,
    string Email,
    string FirstName,
    string LastName,
    DateTime AuthenticatedAt,
    IReadOnlyList<string> AuthenticationMethods,
    string? Locale = null);
