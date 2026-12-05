// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Sockets;

namespace Authora.Infrastructure.Security;

/// <summary>
///     Keeps requests to URLs that administrators configure, e.g. Back-Channel Logout URIs and the Issuers of identity
///     providers, out of Authora's own network: loopback, private, link-local (cloud metadata), shared and other
///     non-public addresses are refused.
/// </summary>
/// <remarks>
///     The check runs when the connection is made, on the addresses the host name resolves to, and the connection goes
///     to one of exactly those addresses. A host name that resolves to a public address when it is saved and to a
///     private one later (DNS rebinding) is refused too. With a proxy, the connection goes to the proxy, so its address
///     must be public, or private networks must be allowed and the proxy must restrict the targets.
/// </remarks>
public static class PrivateNetworkGuard
{
    /// <summary>
    ///     Creates the primary handler of an HTTP client for configured URLs: no redirects, no cookies, and, unless
    ///     <paramref name="allowPrivateNetworks"/> is set, only connections to public addresses.
    /// </summary>
    /// <param name="allowPrivateNetworks">Whether non-public addresses may be reached, e.g. an identity provider inside the network.</param>
    /// <returns>The handler.</returns>
    public static SocketsHttpHandler CreateHandler(bool allowPrivateNetworks)
    {
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false };

        if (!allowPrivateNetworks)
        {
            handler.ConnectCallback = ConnectToPublicAddressAsync;
        }

        return handler;
    }

    /// <summary>
    ///     Checks whether an address is public: not loopback, unspecified, private (RFC 1918, unique local), shared
    ///     (RFC 6598), link-local, multicast, reserved, or a translation of such an IPv4 address into IPv6.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>True if Authora may connect to the address.</returns>
    public static bool IsPublic(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsPublicIPv4(address.GetAddressBytes()),
            AddressFamily.InterNetworkV6 => IsPublicIPv6(address),
            _ => false
        };
    }

    private static bool IsPublicIPv4(ReadOnlySpan<byte> bytes)
    {
        return bytes switch
        {
            [0, ..] => false,                                   // 0.0.0.0/8 "this network"
            [10, ..] => false,                                  // 10.0.0.0/8 private
            [100, >= 64 and <= 127, ..] => false,               // 100.64.0.0/10 shared (carrier-grade NAT)
            [127, ..] => false,                                 // 127.0.0.0/8 loopback
            [169, 254, ..] => false,                            // 169.254.0.0/16 link-local, cloud metadata
            [172, >= 16 and <= 31, ..] => false,                // 172.16.0.0/12 private
            [192, 0, 0, _] => false,                            // 192.0.0.0/24 IETF protocol assignments
            [192, 168, ..] => false,                            // 192.168.0.0/16 private
            [198, 18 or 19, ..] => false,                       // 198.18.0.0/15 benchmarking
            [>= 224, ..] => false,                              // multicast, reserved, broadcast
            _ => true
        };
    }

    private static bool IsPublicIPv6(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return IsPublicIPv4(address.MapToIPv4().GetAddressBytes());
        }

        if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || address.IsIPv6UniqueLocal)
        {
            return false;
        }

        var bytes = address.GetAddressBytes();

        return bytes switch
        {
            // ::/96, including :: and ::1, and the deprecated IPv4-compatible addresses.
            [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, ..] => false,

            // 64:ff9b::/96 NAT64 and 2002::/16 6to4 carry an IPv4 address, which is checked instead.
            [0x00, 0x64, 0xff, 0x9b, 0, 0, 0, 0, 0, 0, 0, 0, ..] => IsPublicIPv4(bytes.AsSpan(12, 4)),
            [0x20, 0x02, ..] => IsPublicIPv4(bytes.AsSpan(2, 4)),

            // 2001::/32 Teredo hides its IPv4 address, and 2001:db8::/32 is for documentation.
            [0x20, 0x01, 0x00, 0x00, ..] or [0x20, 0x01, 0x0d, 0xb8, ..] => false,
            _ => true
        };
    }

    private static async ValueTask<Stream> ConnectToPublicAddressAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, cancellationToken);

        var allowed = addresses.Where(IsPublic).ToArray();

        if (allowed.Length == 0)
        {
            throw new HttpRequestException(
                $"'{host}' has no public address. Requests to loopback, private and link-local addresses are refused unless AllowPrivateNetworks is set.");
        }

        // Dual mode, so it connects to IPv4 and IPv6 addresses alike. Owned by the stream once connected.
        Socket? socket = new(SocketType.Stream, ProtocolType.Tcp);

        try
        {
            socket.NoDelay = true;
            await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, cancellationToken);

            var stream = new NetworkStream(socket, ownsSocket: true);
            socket = null;

            return stream;
        }
        finally
        {
            socket?.Dispose();
        }
    }
}
