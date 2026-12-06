// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Account.AcceptInvitation;

/// <summary>
///     Represents the request of an invited User to choose their password.
/// </summary>
/// <param name="Token">The one-time token from the link.</param>
/// <param name="Password">The password, following the same policy as every other password.</param>
public sealed record AcceptInvitationRequest(string Token, string Password)
{
    /// <summary>
    ///     Returns a description without the token and the password, so they are not written to logs by accident.
    /// </summary>
    /// <returns>A description of the request.</returns>
    public override string ToString() => "AcceptInvitationRequest(***)";
}
