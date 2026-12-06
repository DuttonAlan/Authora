// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Oidc;

namespace Authora.Core.Application.SigningKeys;

/// <summary>
///     The signing keys and how they are managed.
/// </summary>
/// <param name="KeyManagement" example="Automatic">Where the keys come from: Files or Automatic. Only Automatic keys can be rotated and revoked.</param>
/// <param name="Keys">The keys: those Authora manages, newest first, then the key files.</param>
public sealed record SigningKeysResponse(KeyManagementMode KeyManagement, IReadOnlyList<SigningKeyResponse> Keys);

/// <summary>
///     A signing key. The private key is never returned.
/// </summary>
/// <param name="Id" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of a key Authora manages, or null for a key file.</param>
/// <param name="KeyId" example="NzbLsXh8uDCcd-6MNwXF4W_7noWXFZAfHkxZsRGC9Xs">The kid of the key, as in the JWKS and the headers of the tokens it signed.</param>
/// <param name="Algorithm" example="RS256">The JWS algorithm.</param>
/// <param name="State" example="Active">Next, Active, Retired, Removed, Revoked, or Published for a key file that only verifies.</param>
/// <param name="Source" example="Automatic">File or Automatic.</param>
/// <param name="CreatedAt">When the key was generated and published, or null for a key file.</param>
/// <param name="ActivatesAt">When the key starts or started to sign, or null for a key file.</param>
/// <param name="RetiresAt">When the key stopped signing; for the active key when it is due to stop. Null for a key file and a next key.</param>
/// <param name="RemovesAt">When a retired key is due to be removed from the JWKS, or null.</param>
/// <param name="RemovedAt">When the key was removed from the JWKS, or null while it is published.</param>
/// <param name="RevokedAt">When an administrator revoked the key, or null.</param>
public sealed record SigningKeyResponse(
    Guid? Id,
    string KeyId,
    string Algorithm,
    SigningKeyState State,
    SigningKeySource Source,
    DateTime? CreatedAt,
    DateTime? ActivatesAt,
    DateTime? RetiresAt,
    DateTime? RemovesAt,
    DateTime? RemovedAt,
    DateTime? RevokedAt);
