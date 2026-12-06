// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Authora.Core.Abstractions;
using Authora.Core.Application.Authorization;

using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the admin API of the signing keys with key files, the default: the files are listed read-only, and
///     rotation and revocation are refused.
/// </summary>
/// <param name="factory">The Api under test.</param>
public sealed class SigningKeysFileModeTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetAll_ListsKeyFiles()
    {
        var provider = factory.Services.GetRequiredService<ISigningKeyProvider>();

        using var response = await SendAsync(HttpMethod.Get, "/api/signing-keys", PermissionNames.SigningKeys.Read);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var keys = body.GetProperty("keys").EnumerateArray().ToList();

        Assert.Equal("Files", body.GetProperty("keyManagement").GetString());
        Assert.Equal(provider.PublishedKeys.Select(key => key.KeyId), keys.Select(key => key.GetProperty("keyId").GetString()));
        Assert.Equal(["Active", "Published"], keys.Select(key => key.GetProperty("state").GetString()));
        Assert.All(keys, key =>
        {
            Assert.Equal("File", key.GetProperty("source").GetString());
            Assert.Equal(JsonValueKind.Null, key.GetProperty("id").ValueKind);
        });
    }

    [Fact]
    public async Task RotateAndRevoke_AreConflicts()
    {
        using var rotate = await SendAsync(HttpMethod.Post, "/api/signing-keys/rotate", PermissionNames.SigningKeys.Rotate);
        using var revoke = await SendAsync(HttpMethod.Post, $"/api/signing-keys/{Guid.NewGuid()}/revoke", PermissionNames.SigningKeys.Rotate);

        Assert.Equal(HttpStatusCode.Conflict, rotate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, revoke.StatusCode);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string permission)
    {
        var userId = await factory.CreateUserAsync(permission);
        var token = await factory.IssueAccessTokenAsync(userId, [AdminApiScope.Name]);

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
