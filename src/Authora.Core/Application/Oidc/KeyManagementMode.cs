// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Oidc;

/// <summary>
///     Where the signing keys come from, see <see cref="OidcOptions.KeyManagement"/>.
/// </summary>
public enum KeyManagementMode
{
    /// <summary>
    ///     PEM files the operator creates and replaces (<see cref="OidcOptions.SigningKeyPath"/> and
    ///     <see cref="OidcOptions.AdditionalKeyPaths"/>). The default.
    /// </summary>
    Files,

    /// <summary>
    ///     Authora generates, publishes, rotates and retires its keys itself and keeps them in the database, see
    ///     <see cref="OidcOptions.AutomaticKeys"/>.
    /// </summary>
    Automatic
}
