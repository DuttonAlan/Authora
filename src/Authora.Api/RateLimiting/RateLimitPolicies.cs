// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;

using Authora.Core.Telemetry;

using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Authora.Api.RateLimiting;

/// <summary>
///     Rate limiting policies of Authora, with the limits of <see cref="RateLimitOptions"/>.
/// </summary>
internal static class RateLimitPolicies
{
    /// <summary>
    ///     Limits sign-in attempts per client IP address, against password guessing across many accounts.
    ///     The lockout of a single User is handled by the sign-in itself.
    /// </summary>
    public const string SignIn = "sign-in";

    /// <summary>
    ///     Limits every request, also GET, to the pages that start or complete a sign-in or link through an external
    ///     identity provider, per client IP address: each of them sends requests to the provider or writes to the audit
    ///     log. Shares <see cref="RateLimitOptions.SignInPermitsPerMinute"/> with a counter of its own.
    /// </summary>
    public const string ExternalSignIn = "external-sign-in";

    /// <summary>
    ///     Limits requests to the token, pushed authorization request and revocation endpoints per client IP address.
    /// </summary>
    public const string Token = "token";

    /// <summary>
    ///     Limits requests to the introspection endpoint per client IP address.
    /// </summary>
    public const string Introspection = "introspection";

    /// <summary>
    ///     Limits submissions of the "Forgot password?", the reset and the email verification form per client IP
    ///     address. The number of links per address is limited by the request itself.
    /// </summary>
    public const string PasswordReset = "password-reset";

    /// <summary>
    ///     Limits requests of signed-in Users for a new email verification link per client IP address. The number of
    ///     links per User is limited by the request itself.
    /// </summary>
    public const string EmailVerification = "email-verification";

    /// <summary>
    ///     Limits submissions of the registration and the confirmation form per client IP address. The number of
    ///     emails per address is limited by the processing of the request itself.
    /// </summary>
    public const string Registration = "registration";

    /// <summary>
    ///     Limits requests to export the audit log per client IP address. An export reads many events.
    /// </summary>
    public const string AuditExport = "audit-export";

    /// <summary>
    ///     Registers the policies.
    /// </summary>
    /// <param name="options">The rate limiter options.</param>
    /// <remarks>
    ///     Behind a reverse proxy, the forwarded headers middleware must be configured, otherwise all requests share
    ///     the IP address of the proxy.
    /// </remarks>
    public static void AddAuthoraPolicies(this RateLimiterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // Counted by policy, never by IP address.
        options.OnRejected = (context, _) =>
        {
            var policy = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;

            context.HttpContext.RequestServices.GetRequiredService<AuthoraMetrics>()
                .RateLimitRejection(policy is SignIn or ExternalSignIn or Token or Introspection or PasswordReset or EmailVerification or Registration or AuditExport ? policy : "other");

            return ValueTask.CompletedTask;
        };

        // Only POST submits credentials, so showing the page is not limited.
        options.AddPolicy(SignIn, context => HttpMethods.IsPost(context.Request.Method)
            ? PerIpAddress(context, SignIn, GetOptions(context).SignInPermitsPerMinute)
            : RateLimitPartition.GetNoLimiter(string.Empty));

        // Unlike the sign-in page, these pages act on GET: they call the provider and record failures.
        options.AddPolicy(ExternalSignIn, context => PerIpAddress(context, ExternalSignIn, GetOptions(context).SignInPermitsPerMinute));

        options.AddPolicy(Token, context => PerIpAddress(context, Token, GetOptions(context).TokenPermitsPerMinute));

        options.AddPolicy(Introspection, context => PerIpAddress(context, Introspection, GetOptions(context).IntrospectionPermitsPerMinute));

        // Like sign-in, only POST is limited: opening a link or the form sends nothing.
        options.AddPolicy(PasswordReset, context => HttpMethods.IsPost(context.Request.Method)
            ? PerIpAddress(context, PasswordReset, GetOptions(context).PasswordResetPermitsPerMinute)
            : RateLimitPartition.GetNoLimiter(string.Empty));

        // Only POST sends an email, so showing the page is not limited.
        options.AddPolicy(EmailVerification, context => HttpMethods.IsPost(context.Request.Method)
            ? PerIpAddress(context, EmailVerification, GetOptions(context).EmailVerificationPermitsPerMinute)
            : RateLimitPartition.GetNoLimiter(string.Empty));

        // Only POST queues a registration or creates an account, so opening the form or the link is not limited.
        options.AddPolicy(Registration, context => HttpMethods.IsPost(context.Request.Method)
            ? PerIpAddress(context, Registration, GetOptions(context).RegistrationPermitsPerMinute)
            : RateLimitPartition.GetNoLimiter(string.Empty));

        options.AddPolicy(AuditExport, context => PerIpAddress(context, AuditExport, GetOptions(context).AuditExportPermitsPerMinute));
    }

    /// <summary>
    ///     The address or network whose requests are counted together. An IPv6 connection usually has a whole /64
    ///     network, so its sender could otherwise avoid every limit by changing the address.
    /// </summary>
    /// <param name="address">The IP address of the client, or null if unknown.</param>
    /// <returns>The IPv4 address, also for an IPv4-mapped IPv6 address, or the /64 network of an IPv6 address.</returns>
    internal static string GetClientNetwork(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);

        return $"{new IPAddress(bytes)}/64";
    }

    private static RateLimitOptions GetOptions(HttpContext context)
    {
        return context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
    }

    private static RateLimitPartition<string> PerIpAddress(HttpContext context, string policy, int permitsPerMinute)
    {
        return RateLimitPartition.GetFixedWindowLimiter(
            $"{policy}:{GetClientNetwork(context.Connection.RemoteIpAddress)}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    }
}
