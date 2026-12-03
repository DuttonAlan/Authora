// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.ApiRoles.Create;

/// <summary>
///     Represents the request to create an API Role.
/// </summary>
/// <param name="Name" example="manager">Name of the API Role as released in the roles claim. Unique per API, case-sensitive, printable ASCII without spaces, '"' and '\'. Cannot be changed later.</param>
/// <param name="DisplayName" example="Order manager">Human-readable Name of the API Role.</param>
/// <param name="Description" example="Can approve and cancel orders.">Optional Description of what the API Role allows.</param>
public sealed record CreateApiRoleRequest(
    [Required, StringLength(ApiRole.NameMaxLength, MinimumLength = 1), RegularExpression(ApiRole.NamePattern)] string Name,
    [Required, StringLength(ApiRole.DisplayNameMaxLength, MinimumLength = 1)] string DisplayName,
    [StringLength(ApiRole.DescriptionMaxLength)] string? Description);
