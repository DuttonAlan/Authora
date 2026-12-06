// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Users.Update;

/// <summary>
///     Represents the response for changing the Email of an invited User.
/// </summary>
/// <param name="InvitationSent" example="true">Whether the mail server accepted the new invitation. The earlier one no longer works. After false, send it again with <c>POST /api/users/{id}/invitation</c>.</param>
public sealed record UpdateUserResponse(bool InvitationSent);
