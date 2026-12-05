// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

namespace Authora.Core.Application.Clients;

/// <summary>
///     The public address of the logo of a Client.
/// </summary>
public static class ClientLogoPath
{
    /// <summary>
    ///     The route template of the address.
    /// </summary>
    public const string Template = "/clients/{id:guid}/logo";

    /// <summary>
    ///     The address of a logo with its version, so browsers may cache it for good and still load a new one.
    /// </summary>
    /// <param name="clientId">Id of the Client.</param>
    /// <param name="version">The version of the logo.</param>
    /// <returns>The path, e.g. <c>/clients/0199d1a2-…/logo?v=3f2a9c1d0b7e4a65</c>.</returns>
    public static string For(Guid clientId, string version)
    {
        return string.Create(CultureInfo.InvariantCulture, $"/clients/{clientId}/logo?v={version}");
    }
}
