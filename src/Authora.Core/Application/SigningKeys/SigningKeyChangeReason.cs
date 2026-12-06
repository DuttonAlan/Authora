// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.SigningKeys;

/// <summary>
///     Why a signing key changed, named in the Details of the audit events.
/// </summary>
public static class SigningKeyChangeReason
{
    /// <summary>The schedule of the rotation, including the first key.</summary>
    public const string Scheduled = "Scheduled";

    /// <summary>An administrator started a rotation.</summary>
    public const string Manual = "Manual";

    /// <summary>An administrator revoked a key.</summary>
    public const string Revoked = "Revoked";

    /// <summary>The active key could not be decrypted, e.g. because the Data Protection keys were lost.</summary>
    public const string Recovery = "Recovery";
}
