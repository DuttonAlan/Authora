// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.ApiRoles.Update;

/// <summary>
///     Represents the request to update an API Role. Its Name cannot be changed, because the API checks it.
/// </summary>
/// <param name="DisplayName" example="Order manager">New human-readable Name of the API Role, or null to leave it unchanged.</param>
/// <param name="Description" example="Can approve and cancel orders.">New Description of the API Role, null to leave it unchanged, or an empty string to remove it.</param>
public sealed record UpdateApiRoleRequest(
    [StringLength(ApiRole.DisplayNameMaxLength, MinimumLength = 1)] string? DisplayName,
    [StringLength(ApiRole.DescriptionMaxLength)] string? Description);
