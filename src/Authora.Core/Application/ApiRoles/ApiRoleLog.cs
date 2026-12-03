// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.ApiRoles;

/// <summary>
///     Log messages for changes to API Roles and their assignments to Users and Groups.
/// </summary>
internal static partial class ApiRoleLog
{
    [LoggerMessage(EventId = 21001, Level = LogLevel.Information, Message = "API Role {ApiRoleId} ({ApiRoleName}) of API {ClientId} was created.")]
    public static partial void ApiRoleCreated(this ILogger logger, Guid apiRoleId, string apiRoleName, Guid clientId);

    [LoggerMessage(EventId = 21002, Level = LogLevel.Information, Message = "API Role {ApiRoleId} ({ApiRoleName}) of API {ClientId} was updated.")]
    public static partial void ApiRoleUpdated(this ILogger logger, Guid apiRoleId, string apiRoleName, Guid clientId);

    [LoggerMessage(EventId = 21003, Level = LogLevel.Warning, Message = "API Role {ApiRoleId} ({ApiRoleName}) of API {ClientId} was deleted with its assignments.")]
    public static partial void ApiRoleDeleted(this ILogger logger, Guid apiRoleId, string apiRoleName, Guid clientId);

    [LoggerMessage(EventId = 21004, Level = LogLevel.Information, Message = "API Role {ApiRoleId} ({ApiRoleName}) of API {ClientId} was assigned to User {UserId}.")]
    public static partial void UserApiRoleAssigned(this ILogger logger, Guid userId, Guid apiRoleId, string apiRoleName, Guid clientId);

    [LoggerMessage(EventId = 21005, Level = LogLevel.Information, Message = "API Role {ApiRoleId} ({ApiRoleName}) of API {ClientId} was removed from User {UserId}.")]
    public static partial void UserApiRoleRemoved(this ILogger logger, Guid userId, Guid apiRoleId, string apiRoleName, Guid clientId);

    [LoggerMessage(EventId = 21006, Level = LogLevel.Information, Message = "API Role {ApiRoleId} ({ApiRoleName}) of API {ClientId} was assigned to Group {GroupId} ({GroupName}).")]
    public static partial void GroupApiRoleAssigned(this ILogger logger, Guid groupId, string groupName, Guid apiRoleId, string apiRoleName, Guid clientId);

    [LoggerMessage(EventId = 21007, Level = LogLevel.Information, Message = "API Role {ApiRoleId} ({ApiRoleName}) of API {ClientId} was removed from Group {GroupId} ({GroupName}).")]
    public static partial void GroupApiRoleRemoved(this ILogger logger, Guid groupId, string groupName, Guid apiRoleId, string apiRoleName, Guid clientId);
}
