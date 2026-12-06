// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Users.Create;

/// <summary>
///     Represents the response for creating a User.
/// </summary>
/// <param name="Id" example="3fa85f64-5717-4562-b3fc-2c963f66afa6">Id of the created User.</param>
/// <param name="InvitationSent" example="true">Whether the mail server accepted the invitation, or null if the User was created with a password. After false, send it again with <c>POST /api/users/{id}/invitation</c>.</param>
public sealed record CreateUserResponse(Guid Id, bool? InvitationSent);
