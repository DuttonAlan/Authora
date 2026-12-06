// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.SigningKeys;

/// <summary>
///     The state of a signing key.
/// </summary>
public enum SigningKeyState
{
    /// <summary>Published in the JWKS, but does not sign yet.</summary>
    Next,

    /// <summary>The one key that signs ID Tokens, Logout Tokens and JWT Access Tokens.</summary>
    Active,

    /// <summary>No longer signs, but stays published until the tokens it signed have expired.</summary>
    Retired,

    /// <summary>No longer published; its private key is deleted.</summary>
    Removed,

    /// <summary>Revoked by an administrator: no longer published; its private key is deleted.</summary>
    Revoked,

    /// <summary>A key file of <c>Authora:Oidc:AdditionalKeyPaths</c>: published, never signs.</summary>
    Published
}
