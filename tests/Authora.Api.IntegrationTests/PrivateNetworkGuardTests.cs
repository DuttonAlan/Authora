// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;

using Authora.Infrastructure.Security;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks that requests to URLs administrators configure (Back-Channel Logout URIs, Issuers of identity providers)
///     cannot reach loopback, private and link-local addresses unless private networks are allowed.
/// </summary>
public sealed class PrivateNetworkGuardTests
{
    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("10.1.2.3")]
    [InlineData("100.64.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.0.0.8")]
    [InlineData("192.168.1.1")]
    [InlineData("198.18.0.1")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:169.254.169.254")]
    [InlineData("fe80::1")]
    [InlineData("fc00::1")]
    [InlineData("fd12:3456::1")]
    [InlineData("ff02::1")]
    [InlineData("64:ff9b::a9fe:a9fe")]
    [InlineData("2002:0a00:0001::1")]
    [InlineData("2001:0:4136:e378::1")]
    [InlineData("2001:db8::1")]
    public void IsPublic_NonPublicAddress_IsFalse(string address)
    {
        Assert.False(PrivateNetworkGuard.IsPublic(IPAddress.Parse(address)));
    }

    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("8.8.8.8")]
    [InlineData("100.128.0.1")]
    [InlineData("172.32.0.1")]
    [InlineData("193.99.144.80")]
    [InlineData("::ffff:8.8.8.8")]
    [InlineData("64:ff9b::808:808")]
    [InlineData("2002:0808:0808::1")]
    [InlineData("2606:4700:4700::1111")]
    public void IsPublic_PublicAddress_IsTrue(string address)
    {
        Assert.True(PrivateNetworkGuard.IsPublic(IPAddress.Parse(address)));
    }

    [Theory]
    [InlineData("https://127.0.0.1:1/")]
    [InlineData("https://[::1]:1/")]
    [InlineData("https://localhost:1/")]
    public async Task Handler_RefusesLoopback_BeforeConnecting(string url)
    {
        using var handler = PrivateNetworkGuard.CreateHandler(allowPrivateNetworks: false);
        using var http = new HttpClient(handler, disposeHandler: false);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => http.GetAsync(new Uri(url), TestContext.Current.CancellationToken));

        Assert.Contains("has no public address", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Handler_WithPrivateNetworksAllowed_Connects()
    {
        using var handler = PrivateNetworkGuard.CreateHandler(allowPrivateNetworks: true);
        using var http = new HttpClient(handler, disposeHandler: false);

        // Nothing listens on port 1, so the connection is refused by the system, not by the guard.
        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => http.GetAsync(new Uri("https://127.0.0.1:1/"), TestContext.Current.CancellationToken));

        Assert.DoesNotContain("has no public address", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Handler_FollowsNoRedirects_AndSendsNoCookies()
    {
        using var handler = PrivateNetworkGuard.CreateHandler(allowPrivateNetworks: false);

        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
    }
}
