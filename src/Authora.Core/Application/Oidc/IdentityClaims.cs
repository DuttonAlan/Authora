// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.Oidc;

/// <summary>
///     The identity claims of a User that Authora releases through OpenID Connect, in ID Tokens and at the
///     UserInfo endpoint.
/// </summary>
/// <remarks>
///     <para>
///         Both use <see cref="Get(User, IReadOnlyCollection{string})"/>, so their claims are always consistent.
///         A claim is only released if the token has the Scope that contains it. Claims Authora has no value for
///         (e.g. <c>picture</c> or <c>birthdate</c>) are never returned, not even as <c>null</c>.
///     </para>
///     <para>
///         Authora's admin Roles and Permissions are never released: they only control access to the admin API,
///         which loads them on every request. Applications get released Groups instead (<see cref="Groups"/>), and
///         APIs their own API Roles in Access Tokens, see <see cref="OAuth.Claims.ApplicationClaims"/>.
///     </para>
/// </remarks>
public static class IdentityClaims
{
    /// <summary>
    ///     The Id of the User. Released with <see cref="OidcScopes.OpenId"/>.
    /// </summary>
    public const string Subject = "sub";

    /// <summary>
    ///     First and Last Name of the User. Released with <see cref="OidcScopes.Profile"/>.
    /// </summary>
    public const string Name = "name";

    /// <summary>
    ///     First Name of the User. Released with <see cref="OidcScopes.Profile"/>.
    /// </summary>
    public const string GivenName = "given_name";

    /// <summary>
    ///     Last Name of the User. Released with <see cref="OidcScopes.Profile"/>.
    /// </summary>
    public const string FamilyName = "family_name";

    /// <summary>
    ///     The language the User chose (<see cref="User.Locale"/>), a BCP 47 tag such as <c>de</c>. Released with
    ///     <see cref="OidcScopes.Profile"/>, and omitted when the User chose none.
    /// </summary>
    public const string Locale = "locale";

    /// <summary>
    ///     Email of the User. Released with <see cref="OidcScopes.Email"/>.
    /// </summary>
    public const string Email = "email";

    /// <summary>
    ///     Whether the User proved to receive email at <see cref="Email"/> with a verification link, or an
    ///     administrator marked it as verified, see <see cref="User.IsEmailVerified"/>. Released with
    ///     <see cref="OidcScopes.Email"/>.
    /// </summary>
    public const string EmailVerified = "email_verified";

    /// <summary>
    ///     The Names of the User's Groups that are released to applications (<see cref="Group.IsReleased"/>), as an
    ///     array. Released with <see cref="OidcScopes.Groups"/>, and omitted when the User is in no such Group.
    /// </summary>
    public const string Groups = "groups";

    /// <summary>
    ///     All identity claims Authora can release, for the discovery document.
    /// </summary>
    public static readonly IReadOnlyList<string> All = [Subject, Name, GivenName, FamilyName, Locale, Email, EmailVerified, Groups];

    /// <summary>
    ///     Returns the claims of a User that the Scopes release. <see cref="Subject"/> is always included.
    /// </summary>
    /// <param name="user">The User, with its Groups loaded.</param>
    /// <param name="scopes">The Scope Names of the token.</param>
    /// <returns>The claims by name, with string, boolean or string array values.</returns>
    public static Dictionary<string, object> Get(User user, IReadOnlyCollection<string> scopes)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(scopes);

        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [Subject] = FormatSubject(user.Id)
        };

        if (scopes.Contains(OidcScopes.Profile))
        {
            claims[Name] = $"{user.FirstName} {user.LastName}";
            claims[GivenName] = user.FirstName;
            claims[FamilyName] = user.LastName;

            if (user.Locale is not null)
            {
                claims[Locale] = user.Locale;
            }
        }

        if (scopes.Contains(OidcScopes.Email))
        {
            claims[Email] = user.Email;
            claims[EmailVerified] = user.IsEmailVerified;
        }

        if (scopes.Contains(OidcScopes.Groups))
        {
            var groups = GetReleasedGroupNames(user);

            if (groups.Count > 0)
            {
                claims[Groups] = groups;
            }
        }

        return claims;
    }

    /// <summary>
    ///     Formats the Id of a User as <c>sub</c>. The same for every Client, so it identifies the User within the
    ///     Issuer (public subject identifier, OpenID Connect Core 1.0, Section 8).
    /// </summary>
    /// <param name="userId">The Id of the User.</param>
    /// <returns>The <c>sub</c> value.</returns>
    public static string FormatSubject(Guid userId) => userId.ToString("D");

    /// <summary>
    ///     The Names of the released Groups of a User, ordered by Name. <see cref="User.Groups"/> must be loaded.
    /// </summary>
    private static List<string> GetReleasedGroupNames(User user)
    {
        return user.Groups
            .Where(group => group.IsReleased)
            .Select(group => group.Name)
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
