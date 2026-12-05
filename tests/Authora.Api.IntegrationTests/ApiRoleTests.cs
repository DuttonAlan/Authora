// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Authora.Api.Authentication;
using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks API Roles and released Groups as token claims: the admin API for API Roles and their assignments,
///     <c>roles</c> only for the API in the audience (live at introspection, at issue time in JWTs), <c>groups</c> only
///     with the Scope and only for released Groups (ID Token, UserInfo, introspection, JWTs), and that Authora's own
///     Roles never appear in a token.
/// </summary>
/// <param name="factory">The Api under test.</param>
public sealed class ApiRoleTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Secret = "api-role-test-secret-0123456789abcdef";

    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task AdminApi_CreatesListsUpdatesAndDeletesApiRoles_AndAuditsThem()
    {
        var adminToken = await IssueAdministratorTokenAsync();
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);

        var created = await CreateApiRoleAsync(adminToken, apiId, "manager", "  Order manager ", "Approves orders.");
        Assert.Equal("manager", created.GetProperty("name").GetString());
        Assert.Equal("Order manager", created.GetProperty("displayName").GetString());
        Assert.Equal(apiId, created.GetProperty("clientId").GetGuid());
        var apiRoleId = created.GetProperty("id").GetGuid();

        // Unique per API, but another API may use the same Name.
        using (var duplicate = await SendAdminAsync(HttpMethod.Post, $"/api/clients/{apiId}/api-roles", adminToken, new { Name = "manager", DisplayName = "Again" }))
        {
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        }

        var (_, otherApiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        await CreateApiRoleAsync(adminToken, otherApiId, "manager", "Manager");

        // Roles are only released in tokens for an API, so a Client without Resource Identifier cannot define any.
        var (notApiId, _) = await factory.CreatePublicClientAsync();
        using (var notApi = await SendAdminAsync(HttpMethod.Post, $"/api/clients/{notApiId}/api-roles", adminToken, new { Name = "viewer", DisplayName = "Viewer" }))
        {
            Assert.Equal(HttpStatusCode.Conflict, notApi.StatusCode);
        }

        using (var invalid = await SendAdminAsync(HttpMethod.Post, $"/api/clients/{apiId}/api-roles", adminToken, new { Name = "has space", DisplayName = "Invalid" }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using (var updated = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{apiId}/api-roles/{apiRoleId}", adminToken, new { DisplayName = "Manager", Description = "" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        }

        // The API Role belongs to another Client than the path names.
        using (var wrongApi = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{otherApiId}/api-roles/{apiRoleId}", adminToken, new { DisplayName = "Other" }))
        {
            Assert.Equal(HttpStatusCode.NotFound, wrongApi.StatusCode);
        }

        var listed = Assert.Single(await GetApiRolesAsync(adminToken, apiId));
        Assert.Equal("Manager", listed.GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null, listed.GetProperty("description").ValueKind);

        using (var deleted = await SendAdminAsync(HttpMethod.Delete, $"/api/clients/{apiId}/api-roles/{apiRoleId}", adminToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        using (var again = await SendAdminAsync(HttpMethod.Delete, $"/api/clients/{apiId}/api-roles/{apiRoleId}", adminToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        }

        Assert.Empty(await GetApiRolesAsync(adminToken, apiId));

        var events = await GetAuditTypesAsync(AuditTargetTypes.ApiRole, apiRoleId.ToString());
        Assert.Equal([AuditEventTypes.ApiRoles.Created, AuditEventTypes.ApiRoles.Updated, AuditEventTypes.ApiRoles.Deleted], events);
    }

    [Fact]
    public async Task AdminApi_ChecksPermissions()
    {
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var adminToken = await IssueAdministratorTokenAsync();
        var apiRoleId = (await CreateApiRoleAsync(adminToken, apiId, "viewer", "Viewer")).GetProperty("id").GetGuid();
        var groupId = await CreateGroupAsync(adminToken);
        var targetId = await factory.CreateUserAsync();

        // clients.read lists, but only clients.update changes the API Roles.
        var readerToken = await IssueTokenWithPermissionsAsync(PermissionNames.Clients.Read);
        Assert.Single(await GetApiRolesAsync(readerToken, apiId));

        using (var forbidden = await SendAdminAsync(HttpMethod.Post, $"/api/clients/{apiId}/api-roles", readerToken, new { Name = "editor", DisplayName = "Editor" }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        using (var forbidden = await SendAdminAsync(HttpMethod.Put, $"/api/users/{targetId}/api-roles/{apiRoleId}", readerToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        using (var forbidden = await SendAdminAsync(HttpMethod.Put, $"/api/groups/{groupId}/api-roles/{apiRoleId}", readerToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        // Assigning Authora's Roles does not include rights in the applications.
        var roleAssignerToken = await IssueTokenWithPermissionsAsync(PermissionNames.Users.AssignRoles, PermissionNames.Groups.AssignRoles);

        using (var forbidden = await SendAdminAsync(HttpMethod.Put, $"/api/users/{targetId}/api-roles/{apiRoleId}", roleAssignerToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        using (var forbidden = await SendAdminAsync(HttpMethod.Put, $"/api/groups/{groupId}/api-roles/{apiRoleId}", roleAssignerToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        // API Roles hold no Permissions, so a caller with users.assign-api-roles may assign them to a User without
        // rights, but still not to an administrator, whose Permissions the caller does not hold.
        var assignerToken = await IssueTokenWithPermissionsAsync(PermissionNames.Users.AssignApiRoles);

        using (var assigned = await SendAdminAsync(HttpMethod.Put, $"/api/users/{targetId}/api-roles/{apiRoleId}", assignerToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, assigned.StatusCode);
        }

        var administratorId = await factory.CreateAdministratorAsync();

        using (var denied = await SendAdminAsync(HttpMethod.Put, $"/api/users/{administratorId}/api-roles/{apiRoleId}", assignerToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }

        Assert.Equal(
            [AuditOutcome.Failed],
            await GetAuditOutcomesAsync(AuditEventTypes.Users.ApiRoleAssigned, administratorId.ToString()));
    }

    [Fact]
    public async Task DelegatedCaller_CannotAssignApiRolesToThemselves()
    {
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var adminToken = await IssueAdministratorTokenAsync();
        var apiRoleId = (await CreateApiRoleAsync(adminToken, apiId, "admin", "Admin")).GetProperty("id").GetGuid();
        var (callerId, callerToken) = await CreateCallerAsync(PermissionNames.Users.AssignApiRoles);

        await AssertStatusAsync(HttpStatusCode.Forbidden, HttpMethod.Put, $"/api/users/{callerId}/api-roles/{apiRoleId}", callerToken);

        Assert.Empty((await GetJsonAsync($"/api/users/{callerId}/api-roles", adminToken)).EnumerateArray());
        Assert.Equal(
            [AuditOutcome.Failed],
            await GetAuditOutcomesAsync(AuditEventTypes.Users.ApiRoleAssigned, callerId.ToString()));

        // An administrator may.
        var administratorId = await factory.CreateAdministratorAsync();
        var administratorToken = await factory.IssueAccessTokenAsync(administratorId, [AdminApiScope.Name]);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/users/{administratorId}/api-roles/{apiRoleId}", administratorToken);
    }

    [Fact]
    public async Task DelegatedCaller_CannotAssignApiRolesToTheirOwnGroup()
    {
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var adminToken = await IssueAdministratorTokenAsync();
        var apiRoleId = (await CreateApiRoleAsync(adminToken, apiId, "admin", "Admin")).GetProperty("id").GetGuid();
        var ownGroupId = await CreateGroupAsync(adminToken);
        var otherGroupId = await CreateGroupAsync(adminToken);
        var (callerId, callerToken) = await CreateCallerAsync(PermissionNames.Groups.AssignApiRoles);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{ownGroupId}/members/{callerId}", adminToken);

        await AssertStatusAsync(HttpStatusCode.Forbidden, HttpMethod.Put, $"/api/groups/{ownGroupId}/api-roles/{apiRoleId}", callerToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{otherGroupId}/api-roles/{apiRoleId}", callerToken);

        Assert.Empty((await GetJsonAsync($"/api/users/{callerId}/api-roles", adminToken)).EnumerateArray());
        Assert.Equal(
            [AuditOutcome.Failed],
            await GetAuditOutcomesAsync(AuditEventTypes.Groups.ApiRoleAssigned, ownGroupId.ToString()));
    }

    [Fact]
    public async Task DelegatedCaller_CannotAssignApiRolesToADefaultGroupOfAnIdentityProvider()
    {
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var adminToken = await IssueAdministratorTokenAsync();
        var apiRoleId = (await CreateApiRoleAsync(adminToken, apiId, "admin", "Admin")).GetProperty("id").GetGuid();
        var defaultGroupId = await CreateGroupAsync(adminToken);
        var (providerId, _) = await factory.CreateIdentityProviderAsync(factory.ExternalProviders.Create());

        using (var updated = await SendAdminAsync(HttpMethod.Put, $"/api/identity-providers/{providerId}", adminToken, new { allowSignUp = true, defaultGroupIds = new[] { defaultGroupId } }))
        {
            Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        }

        // The caller is no member, but could sign up through the provider and join the Group with its API Roles.
        var (_, callerToken) = await CreateCallerAsync(PermissionNames.Groups.AssignApiRoles);

        await AssertStatusAsync(HttpStatusCode.Forbidden, HttpMethod.Put, $"/api/groups/{defaultGroupId}/api-roles/{apiRoleId}", callerToken);

        Assert.Equal(
            [AuditOutcome.Failed],
            await GetAuditOutcomesAsync(AuditEventTypes.Groups.ApiRoleAssigned, defaultGroupId.ToString()));

        // An administrator may.
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{defaultGroupId}/api-roles/{apiRoleId}", adminToken);
    }

    [Fact]
    public async Task AddingMembersToGroupWithApiRoles_NeedsThePermission_AndNeverAddsTheCaller()
    {
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var adminToken = await IssueAdministratorTokenAsync();
        var apiRoleId = (await CreateApiRoleAsync(adminToken, apiId, "admin", "Admin")).GetProperty("id").GetGuid();
        var groupId = await CreateGroupAsync(adminToken);
        var plainGroupId = await CreateGroupAsync(adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/api-roles/{apiRoleId}", adminToken);

        // groups.manage-members alone adds members to Groups without API Roles, also the caller.
        var (managerId, managerToken) = await CreateCallerAsync(PermissionNames.Groups.ManageMembers);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{plainGroupId}/members/{managerId}", managerToken);
        await AssertStatusAsync(HttpStatusCode.Forbidden, HttpMethod.Put, $"/api/groups/{groupId}/members/{await factory.CreateUserAsync()}", managerToken);
        await AssertStatusAsync(HttpStatusCode.Forbidden, HttpMethod.Put, $"/api/groups/{groupId}/members/{managerId}", managerToken);

        // With groups.assign-api-roles, others can be added, but not the caller.
        var (delegateId, delegateToken) = await CreateCallerAsync(PermissionNames.Groups.ManageMembers, PermissionNames.Groups.AssignApiRoles);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/members/{await factory.CreateUserAsync()}", delegateToken);
        await AssertStatusAsync(HttpStatusCode.Forbidden, HttpMethod.Put, $"/api/groups/{groupId}/members/{delegateId}", delegateToken);

        Assert.Empty((await GetJsonAsync($"/api/users/{managerId}/api-roles", adminToken)).EnumerateArray());
        Assert.Empty((await GetJsonAsync($"/api/users/{delegateId}/api-roles", adminToken)).EnumerateArray());
    }

    private async Task<(Guid Id, string AccessToken)> CreateCallerAsync(params string[] permissionNames)
    {
        var userId = await factory.CreateUserAsync(permissionNames);

        return (userId, await factory.IssueAccessTokenAsync(userId, [AdminApiScope.Name]));
    }

    [Fact]
    public async Task UserAndGroupAssignments_AreListedAndAudited()
    {
        var adminToken = await IssueAdministratorTokenAsync();
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var manager = (await CreateApiRoleAsync(adminToken, apiId, "manager", "Manager")).GetProperty("id").GetGuid();
        var viewer = (await CreateApiRoleAsync(adminToken, apiId, "viewer", "Viewer")).GetProperty("id").GetGuid();
        var userId = await factory.CreateUserAsync();
        var groupId = await CreateGroupAsync(adminToken);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/users/{userId}/api-roles/{manager}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/users/{userId}/api-roles/{manager}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/api-roles/{viewer}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/api-roles/{manager}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/members/{userId}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NotFound, HttpMethod.Put, $"/api/users/{userId}/api-roles/{Guid.NewGuid()}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NotFound, HttpMethod.Put, $"/api/groups/{groupId}/api-roles/{Guid.NewGuid()}", adminToken);

        var effective = await GetJsonAsync($"/api/users/{userId}/api-roles", adminToken);
        Assert.Equal(["manager", "viewer"], effective.EnumerateArray().Select(apiRole => apiRole.GetProperty("name").GetString()));

        var managerEntry = effective[0];
        Assert.True(managerEntry.GetProperty("isDirect").GetBoolean());
        Assert.Equal(apiId, managerEntry.GetProperty("clientId").GetGuid());
        Assert.Equal(groupId, Assert.Single(managerEntry.GetProperty("groups").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.False(effective[1].GetProperty("isDirect").GetBoolean());

        var group = await GetJsonAsync($"/api/groups/{groupId}", adminToken);
        Assert.Equal(2, group.GetProperty("apiRoles").GetArrayLength());

        // Removing the direct assignment keeps the API Role of the Group.
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/users/{userId}/api-roles/{manager}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/users/{userId}/api-roles/{manager}", adminToken);
        effective = await GetJsonAsync($"/api/users/{userId}/api-roles", adminToken);
        Assert.False(effective[0].GetProperty("isDirect").GetBoolean());

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/groups/{groupId}/api-roles/{manager}", adminToken);
        effective = await GetJsonAsync($"/api/users/{userId}/api-roles", adminToken);
        Assert.Equal(["viewer"], effective.EnumerateArray().Select(apiRole => apiRole.GetProperty("name").GetString()));

        Assert.Equal(
            [AuditEventTypes.Users.ApiRoleAssigned, AuditEventTypes.Users.ApiRoleRemoved],
            (await GetAuditTypesAsync(AuditTargetTypes.User, userId.ToString())).Where(type => type.Contains("api-role", StringComparison.Ordinal)));
        Assert.Equal(
            [AuditEventTypes.Groups.ApiRoleAssigned, AuditEventTypes.Groups.ApiRoleAssigned, AuditEventTypes.Groups.ApiRoleRemoved],
            (await GetAuditTypesAsync(AuditTargetTypes.Group, groupId.ToString())).Where(type => type.Contains("api-role", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Introspection_ReleasesOnlyTheCallingApisRoles_Live()
    {
        var adminToken = await IssueAdministratorTokenAsync();
        var read = await CreateScopeAsync();
        var (_, ordersId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var (_, billingId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var manager = (await CreateApiRoleAsync(adminToken, ordersId, "manager", "Manager")).GetProperty("id").GetGuid();
        var viewer = (await CreateApiRoleAsync(adminToken, ordersId, "viewer", "Viewer")).GetProperty("id").GetGuid();
        var accountant = (await CreateApiRoleAsync(adminToken, billingId, "accountant", "Accountant")).GetProperty("id").GetGuid();
        await CreateApiRoleAsync(adminToken, ordersId, "unassigned", "Unassigned");

        // A User with Authora's administrator Role, which must never appear in a token.
        var userId = await factory.CreateAdministratorAsync();
        var groupId = await CreateGroupAsync(adminToken);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/users/{userId}/api-roles/{manager}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/users/{userId}/api-roles/{accountant}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/api-roles/{viewer}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/members/{userId}", adminToken);

        var token = await factory.IssueAccessTokenAsync(userId, [read], audience: [ordersId, billingId]);

        Assert.Equal(["manager", "viewer"], Roles(await IntrospectAsync(ordersId, token)));
        Assert.Equal(["accountant"], Roles(await IntrospectAsync(billingId, token)));

        // Changes take effect at the next introspection.
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/users/{userId}/api-roles/{manager}", adminToken);
        Assert.Equal(["viewer"], Roles(await IntrospectAsync(ordersId, token)));

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/groups/{groupId}/members/{userId}", adminToken);
        Assert.False((await IntrospectAsync(ordersId, token)).TryGetProperty("roles", out _));

        // Never Authora's admin Roles, and no groups without the Scope.
        var introspection = await IntrospectAsync(billingId, token);
        Assert.DoesNotContain(Role.AdministratorName, Roles(introspection));
        Assert.False(introspection.TryGetProperty("groups", out _));
    }

    [Fact]
    public async Task Introspection_ClientCredentialsToken_HasNoRoles()
    {
        var adminToken = await IssueAdministratorTokenAsync();
        var read = await CreateScopeAsync();
        var (orders, ordersId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        await CreateApiRoleAsync(adminToken, ordersId, "manager", "Manager");
        var serviceId = await CreateConfidentialClientAsync(GrantTypes.ClientCredentials, [read], [], _ => { });

        using var response = await RequestTokenAsync(
            [new("grant_type", "client_credentials"), new("scope", read), new("resource", orders)],
            serviceId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("access_token").GetString()!;

        var introspection = await IntrospectAsync(ordersId, token);
        Assert.True(introspection.GetProperty("active").GetBoolean());
        Assert.False(introspection.TryGetProperty("roles", out _));
        Assert.False(introspection.TryGetProperty("groups", out _));
    }

    [Fact]
    public async Task Groups_OnlyReleasedGroups_OnlyWithScope()
    {
        var adminToken = await IssueAdministratorTokenAsync();
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var userId = await factory.CreateUserAsync();
        var released = $"released-{Guid.NewGuid():N}";
        var releasedId = await CreateGroupAsync(adminToken, released);
        var internalId = await CreateGroupAsync(adminToken);

        using (var update = await SendAdminAsync(HttpMethod.Put, $"/api/groups/{releasedId}", adminToken, new { IsReleased = true }))
        {
            Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        }

        Assert.True((await GetJsonAsync($"/api/groups/{releasedId}", adminToken)).GetProperty("isReleased").GetBoolean());
        Assert.False((await GetJsonAsync($"/api/groups/{internalId}", adminToken)).GetProperty("isReleased").GetBoolean());
        Assert.Contains("IsReleased true", await GetLatestAuditDetailsAsync(AuditEventTypes.Groups.Updated, releasedId.ToString()), StringComparison.Ordinal);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{releasedId}/members/{userId}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{internalId}/members/{userId}", adminToken);

        var (clientId, redirectUri) = await CreateFirstPartyClientAsync("openid", "groups", read);
        var sessionToken = await factory.CreateSessionAsync(userId);

        // With the Scope: in the ID Token, at UserInfo and at introspection, only the released Group.
        var code = await GetCodeAsync(clientId, redirectUri, $"openid groups {read}", [], sessionToken);
        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);
        var accessToken = tokens.GetProperty("access_token").GetString()!;

        var (_, idToken) = await AuthorizationCodeFlow.VerifyIdTokenAsync(_client, tokens.GetProperty("id_token").GetString()!);
        Assert.Equal([released], Groups(idToken));
        Assert.Equal([released], Groups(await GetUserInfoAsync(accessToken)));
        Assert.Equal([released], Groups(await IntrospectAsync(apiId, accessToken)));

        // Live at introspection and UserInfo: the Group is no longer released.
        using (var update = await SendAdminAsync(HttpMethod.Put, $"/api/groups/{releasedId}", adminToken, new { IsReleased = false }))
        {
            Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        }

        Assert.False((await IntrospectAsync(apiId, accessToken)).TryGetProperty("groups", out _));
        Assert.False((await GetUserInfoAsync(accessToken)).TryGetProperty("groups", out _));

        // Without the Scope: nowhere.
        using (var update = await SendAdminAsync(HttpMethod.Put, $"/api/groups/{releasedId}", adminToken, new { IsReleased = true }))
        {
            Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        }

        var withoutScope = await GetCodeAsync(clientId, redirectUri, $"openid {read}", [], sessionToken);
        var withoutTokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, withoutScope);
        var withoutAccessToken = withoutTokens.GetProperty("access_token").GetString()!;
        var (_, withoutIdToken) = await AuthorizationCodeFlow.VerifyIdTokenAsync(_client, withoutTokens.GetProperty("id_token").GetString()!);

        Assert.False(withoutIdToken.TryGetProperty("groups", out _));
        Assert.False((await GetUserInfoAsync(withoutAccessToken)).TryGetProperty("groups", out _));
        Assert.False((await IntrospectAsync(apiId, withoutAccessToken)).TryGetProperty("groups", out _));
    }

    [Fact]
    public async Task JwtAccessToken_CarriesRolesAndGroupsAsIssued_UntilRenewed()
    {
        var adminToken = await IssueAdministratorTokenAsync();
        var read = await CreateScopeAsync();
        var (orders, ordersId) = await CreateApiAsync(read, AccessTokenFormat.Jwt);
        var (_, billingId) = await CreateApiAsync(read, AccessTokenFormat.Jwt);
        var manager = (await CreateApiRoleAsync(adminToken, ordersId, "manager", "Manager")).GetProperty("id").GetGuid();
        var accountant = (await CreateApiRoleAsync(adminToken, billingId, "accountant", "Accountant")).GetProperty("id").GetGuid();
        var userId = await factory.CreateUserAsync();
        var group = $"released-{Guid.NewGuid():N}";
        var groupId = await CreateGroupAsync(adminToken, group);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/users/{userId}/api-roles/{manager}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/users/{userId}/api-roles/{accountant}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/members/{userId}", adminToken);

        using (var update = await SendAdminAsync(HttpMethod.Put, $"/api/groups/{groupId}", adminToken, new { IsReleased = true }))
        {
            Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        }

        var (clientId, redirectUri) = await CreateFirstPartyClientAsync("openid", "groups", read);
        var sessionToken = await factory.CreateSessionAsync(userId);

        var code = await GetCodeAsync(clientId, redirectUri, $"openid groups {read}", [orders], sessionToken);
        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);
        var (_, claims) = await AuthorizationCodeFlow.VerifyIdTokenAsync(_client, tokens.GetProperty("access_token").GetString()!);

        // Only the Roles of the API in the audience; the groups Scope is not in the token's scope, but in the Grant.
        Assert.Equal(orders, claims.GetProperty("aud").GetString());
        Assert.Equal(read, claims.GetProperty("scope").GetString());
        Assert.Equal(["manager"], Roles(claims));
        Assert.Equal([group], Groups(claims));

        // The JWT keeps what it was issued with; the next one has the change.
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/users/{userId}/api-roles/{manager}", adminToken);

        using var refreshed = await RequestTokenAsync(
        [
            new("grant_type", "refresh_token"),
            new("client_id", clientId.ToString()),
            new("refresh_token", tokens.GetProperty("refresh_token").GetString()!)
        ]);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);

        var refreshedTokens = await refreshed.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var (_, refreshedClaims) = await AuthorizationCodeFlow.VerifyIdTokenAsync(_client, refreshedTokens.GetProperty("access_token").GetString()!);

        Assert.False(refreshedClaims.TryGetProperty("roles", out _));
        Assert.Equal([group], Groups(refreshedClaims));
    }

    [Fact]
    public async Task DeleteApi_DeletesItsRolesAndAssignments()
    {
        var adminToken = await IssueAdministratorTokenAsync();
        var read = await CreateScopeAsync();
        var (_, apiId) = await CreateApiAsync(read, AccessTokenFormat.Opaque);
        var apiRoleId = (await CreateApiRoleAsync(adminToken, apiId, "manager", "Manager")).GetProperty("id").GetGuid();
        var userId = await factory.CreateUserAsync();
        var groupId = await CreateGroupAsync(adminToken);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/users/{userId}/api-roles/{apiRoleId}", adminToken);
        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Put, $"/api/groups/{groupId}/api-roles/{apiRoleId}", adminToken);

        await AssertStatusAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/clients/{apiId}", adminToken);

        Assert.Equal(0, (await GetJsonAsync($"/api/users/{userId}/api-roles", adminToken)).GetArrayLength());
        Assert.Equal(0, (await GetJsonAsync($"/api/groups/{groupId}", adminToken)).GetProperty("apiRoles").GetArrayLength());

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        Assert.False(await context.ApiRoles.AnyAsync(apiRole => apiRole.Id == apiRoleId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Discovery_AdvertisesGroupsScopeAndClaim()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", TestContext.Current.CancellationToken);

        Assert.Contains("groups", document.GetProperty("scopes_supported").EnumerateArray().Select(value => value.GetString()));
        Assert.Contains("groups", document.GetProperty("claims_supported").EnumerateArray().Select(value => value.GetString()));
    }

    private static List<string?> Roles(JsonElement claims)
    {
        return claims.TryGetProperty("roles", out var roles) ? roles.EnumerateArray().Select(role => role.GetString()).ToList() : [];
    }

    private static List<string?> Groups(JsonElement claims)
    {
        return claims.TryGetProperty("groups", out var groups) ? groups.EnumerateArray().Select(group => group.GetString()).ToList() : [];
    }

    private async Task<string> IssueAdministratorTokenAsync()
    {
        var administratorId = await factory.CreateAdministratorAsync();

        return await factory.IssueAccessTokenAsync(administratorId, [AdminApiScope.Name]);
    }

    private async Task<string> IssueTokenWithPermissionsAsync(params string[] permissionNames)
    {
        var userId = await factory.CreateUserAsync(permissionNames);

        return await factory.IssueAccessTokenAsync(userId, [AdminApiScope.Name]);
    }

    private async Task<string> CreateScopeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var name = $"roles{Guid.NewGuid():N}.read";
        context.Scopes.Add(Scope.Create(name, "Read"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return name;
    }

    private async Task<(string Identifier, Guid Id)> CreateApiAsync(string servedScope, AccessTokenFormat format)
    {
        var identifier = $"https://{Guid.NewGuid():N}.example.com/api";
        var id = await CreateConfidentialClientAsync(GrantTypes.AuthorizationCode, [], [servedScope], client =>
        {
            client.SetResourceIdentifier(identifier, allowHttp: false);
            client.SetAccessTokenFormat(format);
        });

        return (identifier, id);
    }

    private async Task<Guid> CreateConfidentialClientAsync(
        GrantTypes grantTypes,
        string[] allowedScopes,
        string[] servedScopes,
        Action<Client> configure)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var secretHasher = scope.ServiceProvider.GetRequiredService<ISecretHasher>();

        var client = Client.Create("API Role test", ClientType.Confidential);
        client.SetAllowedGrantTypes(grantTypes);
        client.AddSecret(secretHasher.Hash(Secret), DateTime.UtcNow, expiresAt: null);

        foreach (var allowed in await context.Scopes.Where(allowed => allowedScopes.Contains(allowed.Name)).ToListAsync(TestContext.Current.CancellationToken))
        {
            client.AllowScope(allowed);
        }

        foreach (var served in await context.Scopes.Where(served => servedScopes.Contains(served.Name)).ToListAsync(TestContext.Current.CancellationToken))
        {
            client.ServeScope(served);
        }

        configure(client);

        context.Clients.Add(client);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return client.Id;
    }

    private async Task<(Guid ClientId, string RedirectUri)> CreateFirstPartyClientAsync(params string[] scopeNames)
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync(scopeNames);

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var client = await context.Clients.SingleAsync(client => client.Id == clientId, TestContext.Current.CancellationToken);

        client.SetFirstParty(true);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (clientId, redirectUri);
    }

    private async Task<Guid> CreateGroupAsync(string adminToken, string? name = null)
    {
        using var response = await SendAdminAsync(
            HttpMethod.Post,
            "/api/groups",
            adminToken,
            new { Name = name ?? $"group-{Guid.NewGuid():N}", DisplayName = "API Role Test" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("id").GetGuid();
    }

    private async Task<JsonElement> CreateApiRoleAsync(string adminToken, Guid apiId, string name, string displayName, string? description = null)
    {
        using var response = await SendAdminAsync(
            HttpMethod.Post,
            $"/api/clients/{apiId}/api-roles",
            adminToken,
            new { Name = name, DisplayName = displayName, Description = description });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private async Task<List<JsonElement>> GetApiRolesAsync(string accessToken, Guid apiId)
    {
        return (await GetJsonAsync($"/api/clients/{apiId}/api-roles", accessToken)).EnumerateArray().ToList();
    }

    private async Task<string> GetCodeAsync(Guid clientId, string redirectUri, string scope, IReadOnlyList<string> resources, string sessionToken)
    {
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, scope)
            .Select(parameter => new KeyValuePair<string, string?>(parameter.Key, parameter.Value))
            .Concat(resources.Select(resource => new KeyValuePair<string, string?>("resource", resource)));

        using var request = new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString("/oauth/authorize", parameters));
        request.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}");

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

        return QueryHelpers.ParseQuery(response.Headers.Location!.Query)["code"].Single()!;
    }

    private async Task<HttpResponseMessage> RequestTokenAsync(IEnumerable<KeyValuePair<string, string>> form, Guid? basicClientId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/token") { Content = new FormUrlEncodedContent(form) };

        if (basicClientId is { } id)
        {
            request.Headers.Authorization = BasicAuthorization(id);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<JsonElement> IntrospectAsync(Guid callerId, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/introspect")
        {
            Content = new FormUrlEncodedContent([new("token", token)])
        };
        request.Headers.Authorization = BasicAuthorization(callerId);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var introspection = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.True(introspection.GetProperty("active").GetBoolean());

        return introspection;
    }

    private async Task<JsonElement> GetUserInfoAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/oauth/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private async Task<JsonElement> GetJsonAsync(string path, string accessToken)
    {
        using var response = await SendAdminAsync(HttpMethod.Get, path, accessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private async Task AssertStatusAsync(HttpStatusCode expected, HttpMethod method, string path, string accessToken)
    {
        using var response = await SendAdminAsync(method, path, accessToken);

        Assert.Equal(expected, response.StatusCode);
    }

    private async Task<HttpResponseMessage> SendAdminAsync(HttpMethod method, string path, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> GetAuditTypesAsync(string targetType, string targetId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.AuditEvents
            .Where(auditEvent => auditEvent.TargetType == targetType && auditEvent.TargetId == targetId && auditEvent.Outcome == AuditOutcome.Succeeded)
            .OrderBy(auditEvent => auditEvent.Id)
            .Select(auditEvent => auditEvent.Type)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<AuditOutcome>> GetAuditOutcomesAsync(string type, string targetId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.AuditEvents
            .Where(auditEvent => auditEvent.Type == type && auditEvent.TargetId == targetId)
            .OrderBy(auditEvent => auditEvent.Id)
            .Select(auditEvent => auditEvent.Outcome)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> GetLatestAuditDetailsAsync(string type, string targetId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.AuditEvents
            .Where(auditEvent => auditEvent.Type == type && auditEvent.TargetId == targetId)
            .OrderByDescending(auditEvent => auditEvent.Id)
            .Select(auditEvent => auditEvent.Details!)
            .FirstAsync(TestContext.Current.CancellationToken);
    }

    private static AuthenticationHeaderValue BasicAuthorization(Guid clientId)
    {
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{Secret}")));
    }
}
