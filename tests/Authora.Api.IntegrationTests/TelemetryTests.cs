// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Net;

using Authora.Api.Authentication;
using Authora.Core.Application.Account;
using Authora.Core.Application.Account.ChangePassword;
using Authora.Core.Telemetry;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;

using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the metrics and spans of Authora: the counters of sign-ins, lockouts, issued tokens, token reuse and
///     rate limits, the <c>IssueToken</c> span without personal data, the handling of incoming trace context, and that
///     the OpenTelemetry SDK is only registered when it is turned on.
/// </summary>
public sealed class TelemetryTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Password = "correct-horse-battery-staple";

    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task SignIn_CountsSucceededAndFailed()
    {
        using var signIns = Collect(factory, AuthoraMetrics.Instruments.SignIns);
        var (_, email) = await factory.CreateUserWithPasswordAsync(Password);

        using (var succeeded = await SignInAsync(_client, email, Password))
        {
            Assert.Equal(HttpStatusCode.Redirect, succeeded.StatusCode);
        }

        using (var failed = await SignInAsync(_client, email, "wrong-password"))
        {
            Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
        }

        Assert.Equal(1, Sum(signIns, ("result", "succeeded"), ("method", "password")));
        Assert.Equal(1, Sum(signIns, ("result", "failed"), ("method", "password")));
    }

    [Fact]
    public async Task SignIn_TooManyWrongPasswords_CountsLockoutAndLockedOut()
    {
        using var signIns = Collect(factory, AuthoraMetrics.Instruments.SignIns);
        using var lockouts = Collect(factory, AuthoraMetrics.Instruments.Lockouts);
        var (_, email) = await factory.CreateUserWithPasswordAsync(Password);
        var maxFailedAttempts = new SignInOptions().MaxFailedAttempts;

        for (var attempt = 0; attempt < maxFailedAttempts; attempt++)
        {
            using var wrong = await SignInAsync(_client, email, "wrong-password");
        }

        using (await SignInAsync(_client, email, Password))
        {
        }

        Assert.Equal(1, Sum(lockouts));
        Assert.Equal(maxFailedAttempts, Sum(signIns, ("result", "failed")));
        Assert.Equal(1, Sum(signIns, ("result", "locked_out"), ("method", "password")));
        Assert.Equal(0, Sum(signIns, ("result", "succeeded")));
    }

    [Fact]
    public async Task ChangePassword_TooManyWrongPasswords_CountsLockout()
    {
        using var lockouts = Collect(factory, AuthoraMetrics.Instruments.Lockouts);
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        await factory.CreateSessionAsync(userId);

        for (var attempt = 0; attempt < new SignInOptions().MaxFailedAttempts; attempt++)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var session = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Sessions
                .SingleAsync(session => session.UserId == userId, TestContext.Current.CancellationToken);

            await scope.ServiceProvider.GetRequiredService<ChangePasswordService>().ExecuteAsync(
                userId,
                session.Id,
                new ChangePasswordRequest("wrong-password", "another-correct-horse-battery"),
                TestContext.Current.CancellationToken);
        }

        Assert.Equal(1, Sum(lockouts));
    }

    [Fact]
    public async Task TokenRequest_CountsIssuedTokens()
    {
        using var issued = Collect(factory, AuthoraMetrics.Instruments.TokensIssued);
        var (clientId, redirectUri, code) = await GetCodeAsync();

        await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);

        Assert.Equal(1, Sum(issued, ("grant_type", "authorization_code"), ("token_type", "access_token"), ("format", "opaque"), ("dpop", "false")));
        Assert.Equal(1, Sum(issued, ("grant_type", "authorization_code"), ("token_type", "refresh_token"), ("format", "opaque"), ("dpop", "false")));
        Assert.Equal(1, Sum(issued, ("grant_type", "authorization_code"), ("token_type", "id_token"), ("format", "jwt"), ("dpop", "false")));
        Assert.Equal(3, Sum(issued));
    }

    [Fact]
    public async Task RefreshTokenReuse_IsCountedWithTheError()
    {
        var (clientId, redirectUri, code) = await GetCodeAsync();
        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);
        var refreshToken = tokens.GetProperty("refresh_token").GetString()!;

        using var issued = Collect(factory, AuthoraMetrics.Instruments.TokensIssued);
        using var reuse = Collect(factory, AuthoraMetrics.Instruments.TokenReuseDetected);
        using var errors = Collect(factory, AuthoraMetrics.Instruments.TokenErrors);

        using (var first = await RefreshAsync(clientId, refreshToken))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        using (var second = await RefreshAsync(clientId, refreshToken))
        {
            Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        }

        Assert.Equal(1, Sum(issued, ("grant_type", "refresh_token"), ("token_type", "access_token")));
        Assert.Equal(1, Sum(reuse, ("kind", "refresh_token")));
        Assert.Equal(1, Sum(errors, ("endpoint", "token"), ("error", "invalid_grant")));
    }

    [Fact]
    public async Task RateLimitRejection_IsCountedByPolicy()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("Authora:RateLimiting:TokenPermitsPerMinute", "1"));
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress });
        using var rejections = Collect(limited, AuthoraMetrics.Instruments.RateLimitRejections);

        var statusCodes = new List<HttpStatusCode>();

        for (var i = 0; i < 2; i++)
        {
            using var content = new FormUrlEncodedContent([new("grant_type", "client_credentials")]);
            using var response = await client.PostAsync("/oauth/token", content, TestContext.Current.CancellationToken);
            statusCodes.Add(response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statusCodes[1]);
        Assert.Equal(1, Sum(rejections, ("policy", "token")));
    }

    [Fact]
    public async Task TokenRequest_RecordsIssueTokenSpan_WithoutPersonalData()
    {
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        var sessionToken = await factory.CreateSessionAsync(userId);
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid", "email");
        var code = await AuthorizationCodeFlow.GetCodeAsync(
            _client,
            AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid email"),
            sessionToken);

        using var recorder = new ActivityRecorder(AuthoraTelemetry.Name, "Npgsql");

        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);

        var span = Assert.Single(recorder.FindByClient(AuthoraTelemetry.Spans.IssueToken, clientId));
        Assert.Equal("authorization_code", span.GetTagItem(AuthoraTelemetry.Attributes.GrantType));
        Assert.Equal("succeeded", span.GetTagItem(AuthoraTelemetry.Attributes.Result));
        Assert.Null(span.GetTagItem(AuthoraTelemetry.Attributes.OAuthError));
        Assert.Equal(ActivityStatusCode.Unset, span.Status);

        // The span and its children, e.g. the database queries: SQL text, never values.
        var trace = recorder.Stopped.Where(activity => activity.TraceId == span.TraceId).ToList();
        Assert.Contains(trace, activity => activity.Source.Name == "Npgsql");

        var recorded = trace
            .SelectMany(activity => activity.TagObjects.Select(tag => Convert.ToString(tag.Value, CultureInfo.InvariantCulture) ?? string.Empty)
                .Append(activity.DisplayName)
                .Append(activity.StatusDescription ?? string.Empty)
                .Concat(activity.Events.SelectMany(activityEvent => activityEvent.Tags.Select(tag => Convert.ToString(tag.Value, CultureInfo.InvariantCulture) ?? string.Empty))))
            .ToList();

        string[] personal =
        [
            userId.ToString(),
            email,
            code,
            sessionToken,
            AuthorizationCodeFlow.CodeVerifier,
            tokens.GetProperty("access_token").GetString()!,
            tokens.GetProperty("refresh_token").GetString()!,
            tokens.GetProperty("id_token").GetString()!
        ];

        foreach (var value in personal)
        {
            Assert.DoesNotContain(recorded, text => text.Contains(value, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task FailedTokenRequest_RecordsTheErrorCode()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        using var recorder = new ActivityRecorder(AuthoraTelemetry.Name);

        using (var response = await ExchangeInvalidCodeAsync(_client, clientId, redirectUri, traceparent: null))
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        var span = Assert.Single(recorder.FindByClient(AuthoraTelemetry.Spans.IssueToken, clientId));
        Assert.Equal("invalid_grant", span.GetTagItem(AuthoraTelemetry.Attributes.OAuthError));
        Assert.Equal("failed", span.GetTagItem(AuthoraTelemetry.Attributes.Result));
        Assert.Equal(ActivityStatusCode.Error, span.Status);
    }

    [Fact]
    public async Task IncomingTraceContext_IsIgnoredByDefault()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var traceId = ActivityTraceId.CreateRandom();

        // Listens to ASP.NET Core too, so it creates the span of the request, which would continue the trace.
        using var recorder = new ActivityRecorder(AuthoraTelemetry.Name, "Microsoft.AspNetCore");

        using (await ExchangeInvalidCodeAsync(_client, clientId, redirectUri, $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01"))
        {
        }

        var span = Assert.Single(recorder.FindByClient(AuthoraTelemetry.Spans.IssueToken, clientId));
        Assert.NotEqual(traceId, span.TraceId);
    }

    [Fact]
    public async Task IncomingTraceContext_IsContinued_WhenTrusted()
    {
        await using var trusting = factory.WithWebHostBuilder(builder => builder.UseSetting("Authora:Telemetry:TrustIncomingTraceContext", "true"));
        using var client = trusting.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress });

        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var traceId = ActivityTraceId.CreateRandom();

        using var recorder = new ActivityRecorder(AuthoraTelemetry.Name, "Microsoft.AspNetCore");

        using (await ExchangeInvalidCodeAsync(client, clientId, redirectUri, $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01"))
        {
        }

        var span = Assert.Single(recorder.FindByClient(AuthoraTelemetry.Spans.IssueToken, clientId));
        Assert.Equal(traceId, span.TraceId);
    }

    [Fact]
    public void Disabled_RegistersNoOpenTelemetryProvider()
    {
        Assert.Null(factory.Services.GetService<TracerProvider>());
        Assert.Null(factory.Services.GetService<MeterProvider>());
        Assert.Null(factory.Services.GetService<LoggerProvider>());
    }

    [Fact]
    public async Task Enabled_RegistersTheProviders()
    {
        await using var enabled = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Authora:Telemetry:Enabled", "true");

            // Nothing listens there; the export fails quietly.
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "http://127.0.0.1:9");
        });

        Assert.NotNull(enabled.Services.GetService<TracerProvider>());
        Assert.NotNull(enabled.Services.GetService<MeterProvider>());

        // Logs are only exported when turned on separately.
        Assert.Null(enabled.Services.GetService<LoggerProvider>());

        using var client = enabled.CreateClient();
        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void RequestSpans_LoseUrlAndAddress_WhenTheyEnd()
    {
        using var activity = new Activity("POST");
        activity.SetTag("url.full", "https://rp.example/logout/3f2b8c1e");
        activity.SetTag("url.path", "/api/users/3f2b8c1e");
        activity.SetTag("url.query", "?id=3f2b8c1e");
        activity.SetTag("client.address", "203.0.113.7");
        activity.SetTag("network.peer.address", "203.0.113.7");
        activity.SetTag("http.route", "api/users/{id}");
        activity.SetTag("server.address", "rp.example");

        // Called for every span, also one of a request that failed without a response.
        using var remover = new Telemetry.TelemetryServiceCollectionExtensions.PersonalAttributeRemover();
        remover.OnEnd(activity);

        foreach (var attribute in Telemetry.TelemetryServiceCollectionExtensions.RemovedRequestAttributes)
        {
            Assert.Null(activity.GetTagItem(attribute));
        }

        Assert.Equal("api/users/{id}", activity.GetTagItem("http.route"));
        Assert.Equal("rp.example", activity.GetTagItem("server.address"));
    }

    [Fact]
    public void Startup_WithInvalidSampleRatio_DoesNotStart()
    {
        using var misconfigured = factory.WithWebHostBuilder(builder => builder.UseSetting("Authora:Telemetry:TraceSampleRatio", "1.5"));

        var exception = Assert.ThrowsAny<Exception>(() => misconfigured.Server);

        Assert.Contains("Authora:Telemetry:TraceSampleRatio", exception.ToString(), StringComparison.Ordinal);
    }

    private static MetricCollector<long> Collect(WebApplicationFactory<Program> host, string instrument)
    {
        // Created through the Meter factory of the host, so only its own measurements are collected.
        return new MetricCollector<long>(host.Services.GetRequiredService<IMeterFactory>(), AuthoraTelemetry.Name, instrument);
    }

    private static long Sum(MetricCollector<long> collector, params (string Key, string Value)[] tags)
    {
        return collector.GetMeasurementSnapshot()
            .Where(measurement => tags.All(tag =>
                measurement.Tags.TryGetValue(tag.Key, out var value) && string.Equals(value as string, tag.Value, StringComparison.Ordinal)))
            .Sum(measurement => measurement.Value);
    }

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string email, string password)
    {
        string token;
        string cookie;

        using (var page = await client.GetAsync(SessionAuthenticationHandler.SignInPath, TestContext.Current.CancellationToken))
        {
            (token, cookie) = await AuthorizationCodeFlow.ReadAntiforgeryAsync(page);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, SessionAuthenticationHandler.SignInPath)
        {
            Content = new FormUrlEncodedContent(
            [
                new("Email", email),
                new("Password", password),
                new("__RequestVerificationToken", token)
            ])
        };
        request.Headers.Add("Cookie", cookie);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> ExchangeInvalidCodeAsync(HttpClient client, Guid clientId, string redirectUri, string? traceparent)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/token")
        {
            Content = new FormUrlEncodedContent(
            [
                new("grant_type", "authorization_code"),
                new("client_id", clientId.ToString()),
                new("code", "not-a-code"),
                new("redirect_uri", redirectUri),
                new("code_verifier", AuthorizationCodeFlow.CodeVerifier)
            ])
        };

        if (traceparent is not null)
        {
            request.Headers.Add("traceparent", traceparent);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<(Guid ClientId, string RedirectUri, string Code)> GetCodeAsync()
    {
        var userId = await factory.CreateUserAsync();
        var sessionToken = await factory.CreateSessionAsync(userId);
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var code = await AuthorizationCodeFlow.GetCodeAsync(
            _client,
            AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"),
            sessionToken);

        return (clientId, redirectUri, code);
    }

    private async Task<HttpResponseMessage> RefreshAsync(Guid clientId, string refreshToken)
    {
        using var content = new FormUrlEncodedContent(
        [
            new("grant_type", "refresh_token"),
            new("client_id", clientId.ToString()),
            new("refresh_token", refreshToken)
        ]);

        return await _client.PostAsync("/oauth/token", content, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Records the stopped spans of some sources, of all tests that run at the same time; tests find theirs by the
    ///     Client.
    /// </summary>
    private sealed class ActivityRecorder : IDisposable
    {
        private readonly ActivityListener _listener;

        public ActivityRecorder(params string[] sources)
        {
            _listener = new ActivityListener
            {
                ShouldListenTo = source => sources.Contains(source.Name, StringComparer.Ordinal),
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = Stopped.Enqueue
            };

            ActivitySource.AddActivityListener(_listener);
        }

        public ConcurrentQueue<Activity> Stopped { get; } = new();

        public IEnumerable<Activity> FindByClient(string name, Guid clientId)
        {
            return Stopped.Where(activity =>
                activity.OperationName == name
                && activity.GetTagItem(AuthoraTelemetry.Attributes.ClientId) as string == clientId.ToString());
        }

        public void Dispose()
        {
            _listener.Dispose();
        }
    }
}
