// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;

using Authora.Core.Abstractions;
using Authora.Core.Application.Account;
using Authora.Core.Application.OAuth;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Telemetry;

/// <summary>
///     The instruments of the Meter <c>Authora</c> (<see cref="AuthoraTelemetry.Name"/>): counters the services add to,
///     and two gauges read from the database.
/// </summary>
/// <remarks>
///     <para>
///         Plain <c>System.Diagnostics.Metrics</c>: the OpenTelemetry SDK, wired in Authora.Api, exports them only
///         when <c>Authora:Telemetry:Enabled</c> is set. Without a listener, adding to a counter costs next to nothing.
///     </para>
///     <para>
///         Tags only take values from small fixed sets (the constants of the nested classes), never User Ids, Emails,
///         IP addresses, Client Ids or anything else a request chooses freely, so the number of series stays bounded
///         and no personal data reaches the monitoring.
///     </para>
/// </remarks>
public sealed class AuthoraMetrics
{
    /// <summary>
    ///     How long a value read from the database for a gauge is reused.
    /// </summary>
    public static readonly TimeSpan GaugeRefreshInterval = TimeSpan.FromMinutes(1);

    // The error codes counted by name; any other value, e.g. from a future code path, is counted as "other".
    private static readonly HashSet<string> KnownOAuthErrors = new(
        [
            OAuthErrors.InvalidRequest,
            OAuthErrors.InvalidClient,
            OAuthErrors.InvalidGrant,
            OAuthErrors.UnauthorizedClient,
            OAuthErrors.UnsupportedGrantType,
            OAuthErrors.UnsupportedResponseType,
            OAuthErrors.InvalidScope,
            OAuthErrors.InvalidTarget,
            OAuthErrors.AccessDenied,
            OAuthErrors.LoginRequired,
            OAuthErrors.ConsentRequired,
            OAuthErrors.InteractionRequired,
            OAuthErrors.RequestNotSupported,
            OAuthErrors.RequestUriNotSupported,
            OAuthErrors.InvalidRequestUri,
            OAuthErrors.RegistrationNotSupported,
            OAuthErrors.InvalidToken,
            OAuthErrors.InsufficientScope,
            OAuthErrors.InvalidDpopProof,
            OAuthErrors.UseDpopNonce
        ],
        StringComparer.Ordinal);

    private readonly Counter<long> _signIns;

    private readonly Counter<long> _secondFactors;

    private readonly Counter<long> _lockouts;

    private readonly Counter<long> _tokensIssued;

    private readonly Counter<long> _tokenErrors;

    private readonly Counter<long> _tokenReuse;

    private readonly Counter<long> _rateLimitRejections;

    private readonly Counter<long> _backchannelLogoutDeliveries;

    private readonly Counter<long> _webhookDeliveries;

    private readonly Counter<long> _emailsSent;

    /// <summary>
    ///     Creates the instruments.
    /// </summary>
    /// <param name="meterFactory">Creates the Meter, one per host.</param>
    /// <param name="scopeFactory">Creates the scopes in which the gauges read the database.</param>
    /// <param name="signInOptions">The idle timeout that decides whether a Session is active.</param>
    /// <param name="timeProvider">The TimeProvider for the gauges.</param>
    /// <param name="logger">The Logger to record failed reads of the gauges.</param>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The IMeterFactory owns the Meter and disposes it with the host.")]
    public AuthoraMetrics(
        IMeterFactory meterFactory,
        IServiceScopeFactory scopeFactory,
        IOptions<SignInOptions> signInOptions,
        TimeProvider timeProvider,
        ILogger<AuthoraMetrics> logger)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);
        ArgumentNullException.ThrowIfNull(signInOptions);

        var meter = meterFactory.Create(AuthoraTelemetry.Name, AuthoraTelemetry.Version);

        _signIns = meter.CreateCounter<long>(
            Instruments.SignIns,
            "{sign_in}",
            "Sign-ins by result and first factor.");
        _secondFactors = meter.CreateCounter<long>(
            Instruments.SecondFactors,
            "{verification}",
            "Verifications of a second factor by method and result.");
        _lockouts = meter.CreateCounter<long>(
            Instruments.Lockouts,
            "{lockout}",
            "Users locked out after too many failed sign-in attempts.");
        _tokensIssued = meter.CreateCounter<long>(
            Instruments.TokensIssued,
            "{token}",
            "Tokens issued by the token endpoint.");
        _tokenErrors = meter.CreateCounter<long>(
            Instruments.TokenErrors,
            "{error}",
            "OAuth error responses by endpoint and error code.");
        _tokenReuse = meter.CreateCounter<long>(
            Instruments.TokenReuseDetected,
            "{event}",
            "Reused Authorization Codes, Refresh Tokens and DPoP proofs.");
        _rateLimitRejections = meter.CreateCounter<long>(
            Instruments.RateLimitRejections,
            "{request}",
            "Requests rejected by a rate limit.");
        _backchannelLogoutDeliveries = meter.CreateCounter<long>(
            Instruments.BackchannelLogoutDeliveries,
            "{notification}",
            "Back-channel logout notifications processed by result.");
        _webhookDeliveries = meter.CreateCounter<long>(
            Instruments.WebhookDeliveries,
            "{delivery}",
            "Audit events delivered to webhooks by result.");
        _emailsSent = meter.CreateCounter<long>(
            Instruments.EmailsSent,
            "{email}",
            "Emails sent through SMTP by purpose and result.");

        var activeSessions = new CachedGauge(
            scopeFactory,
            timeProvider,
            logger,
            Instruments.ActiveSessions,
            (services, now, cancellationToken) => services.GetRequiredService<ISessionRepository>()
                .CountActiveSessions(now, signInOptions.Value.SessionIdleTimeout, cancellationToken));

        var unsealedEvents = new CachedGauge(
            scopeFactory,
            timeProvider,
            logger,
            Instruments.UnsealedAuditEvents,
            async (services, now, cancellationToken) => await services.GetRequiredService<IAuditChainRepository>()
                .CountUnsealedEvents(now, cancellationToken));

        meter.CreateObservableGauge(
            Instruments.ActiveSessions,
            activeSessions.Observe,
            "{session}",
            "Sessions that have not ended, expired or been idle too long. Read from the database at most once a minute.");
        meter.CreateObservableGauge(
            Instruments.UnsealedAuditEvents,
            unsealedEvents.Observe,
            "{event}",
            "Audit events not yet sealed into the hash chain. Read from the database at most once a minute.");
    }

    /// <summary>
    ///     Counts a sign-in.
    /// </summary>
    /// <param name="result">One of <see cref="SignInResults"/>.</param>
    /// <param name="method">One of <see cref="SignInMethods"/>.</param>
    public void SignIn(string result, string method)
    {
        _signIns.Add(1, new(Tags.Result, result), new(Tags.Method, method));
    }

    /// <summary>
    ///     Counts the verification of a second factor.
    /// </summary>
    /// <param name="method">One of <see cref="SecondFactorMethods"/>.</param>
    /// <param name="succeeded">Whether the response was correct.</param>
    public void SecondFactor(string method, bool succeeded)
    {
        _secondFactors.Add(1, new(Tags.Method, method), new(Tags.Result, succeeded ? Results.Succeeded : Results.Failed));
    }

    /// <summary>
    ///     Counts a User locked out after too many failed attempts.
    /// </summary>
    public void Lockout()
    {
        _lockouts.Add(1);
    }

    /// <summary>
    ///     Counts an issued token.
    /// </summary>
    /// <param name="grantType">The grant type of the request, one Authora supports.</param>
    /// <param name="tokenType">One of <see cref="TokenTypes"/>.</param>
    /// <param name="jwt">Whether the token is a JWT, otherwise opaque.</param>
    /// <param name="dpop">Whether the token is bound to a key with DPoP.</param>
    public void TokenIssued(string grantType, string tokenType, bool jwt, bool dpop)
    {
        _tokensIssued.Add(
            1,
            new(Tags.GrantType, grantType),
            new(Tags.TokenType, tokenType),
            new(Tags.Format, jwt ? TokenFormats.Jwt : TokenFormats.Opaque),
            new(Tags.Dpop, dpop ? "true" : "false"));
    }

    /// <summary>
    ///     Counts an OAuth error response.
    /// </summary>
    /// <param name="endpoint">One of <see cref="Endpoints"/>.</param>
    /// <param name="error">The OAuth error code. Codes Authora does not define are counted as <c>other</c>.</param>
    public void TokenError(string endpoint, string? error)
    {
        var code = error is not null && KnownOAuthErrors.Contains(error) ? error : "other";

        _tokenErrors.Add(1, new(Tags.Endpoint, endpoint), new(Tags.Error, code));
    }

    /// <summary>
    ///     Counts a detected reuse.
    /// </summary>
    /// <param name="kind">One of <see cref="ReuseKinds"/>.</param>
    public void TokenReuseDetected(string kind)
    {
        _tokenReuse.Add(1, new KeyValuePair<string, object?>(Tags.Kind, kind));
    }

    /// <summary>
    ///     Counts a request rejected by a rate limit.
    /// </summary>
    /// <param name="policy">The name of the rate limit policy, a fixed name such as <c>sign-in</c>.</param>
    public void RateLimitRejection(string policy)
    {
        _rateLimitRejections.Add(1, new KeyValuePair<string, object?>(Tags.Policy, policy));
    }

    /// <summary>
    ///     Counts a processed back-channel logout notification.
    /// </summary>
    /// <param name="result">One of <see cref="BackchannelLogoutResults"/>.</param>
    public void BackchannelLogoutDelivery(string result)
    {
        _backchannelLogoutDeliveries.Add(1, new KeyValuePair<string, object?>(Tags.Result, result));
    }

    /// <summary>
    ///     Counts a delivery of an audit event to a webhook.
    /// </summary>
    /// <param name="result">One of <see cref="WebhookDeliveryResults"/>.</param>
    public void WebhookDelivery(string result)
    {
        _webhookDeliveries.Add(1, new KeyValuePair<string, object?>(Tags.Result, result));
    }

    /// <summary>
    ///     Counts an email Authora tried to send.
    /// </summary>
    /// <param name="purpose">One of <see cref="EmailPurposes"/>.</param>
    /// <param name="succeeded">Whether the SMTP server accepted it.</param>
    public void EmailSent(string purpose, bool succeeded)
    {
        _emailsSent.Add(1, new(Tags.Purpose, purpose), new(Tags.Result, succeeded ? Results.Succeeded : Results.Failed));
    }

    /// <summary>
    ///     Names of the instruments.
    /// </summary>
    public static class Instruments
    {
        /// <summary>Counter of sign-ins.</summary>
        public const string SignIns = "authora.sign_ins";

        /// <summary>Counter of second factor verifications.</summary>
        public const string SecondFactors = "authora.second_factors";

        /// <summary>Counter of lockouts.</summary>
        public const string Lockouts = "authora.lockouts";

        /// <summary>Counter of issued tokens.</summary>
        public const string TokensIssued = "authora.tokens.issued";

        /// <summary>Counter of OAuth error responses.</summary>
        public const string TokenErrors = "authora.token.errors";

        /// <summary>Counter of detected reuse.</summary>
        public const string TokenReuseDetected = "authora.token.reuse_detected";

        /// <summary>Counter of requests rejected by a rate limit.</summary>
        public const string RateLimitRejections = "authora.rate_limit.rejections";

        /// <summary>Counter of processed back-channel logout notifications.</summary>
        public const string BackchannelLogoutDeliveries = "authora.backchannel_logout.deliveries";

        /// <summary>Counter of audit events delivered to webhooks.</summary>
        public const string WebhookDeliveries = "authora.webhook.deliveries";

        /// <summary>Counter of emails.</summary>
        public const string EmailsSent = "authora.email.sent";

        /// <summary>Gauge of the audit events not yet sealed.</summary>
        public const string UnsealedAuditEvents = "authora.audit.unsealed_events";

        /// <summary>Gauge of the active Sessions.</summary>
        public const string ActiveSessions = "authora.sessions.active";
    }

    /// <summary>
    ///     Names of the tags.
    /// </summary>
    public static class Tags
    {
        /// <summary>The result.</summary>
        public const string Result = "result";

        /// <summary>The method of a sign-in or second factor.</summary>
        public const string Method = "method";

        /// <summary>The grant type of a token request.</summary>
        public const string GrantType = "grant_type";

        /// <summary>The type of an issued token.</summary>
        public const string TokenType = "token_type";

        /// <summary>The format of an issued token.</summary>
        public const string Format = "format";

        /// <summary>Whether an issued token is bound with DPoP.</summary>
        public const string Dpop = "dpop";

        /// <summary>The endpoint of an OAuth error.</summary>
        public const string Endpoint = "endpoint";

        /// <summary>The OAuth error code.</summary>
        public const string Error = "error";

        /// <summary>What was reused.</summary>
        public const string Kind = "kind";

        /// <summary>The rate limit policy.</summary>
        public const string Policy = "policy";

        /// <summary>The purpose of an email.</summary>
        public const string Purpose = "purpose";
    }

    /// <summary>
    ///     Generic results.
    /// </summary>
    public static class Results
    {
        /// <summary>The operation succeeded.</summary>
        public const string Succeeded = "succeeded";

        /// <summary>The operation failed.</summary>
        public const string Failed = "failed";
    }

    /// <summary>
    ///     Values of <c>result</c> of <c>authora.sign_ins</c>.
    /// </summary>
    public static class SignInResults
    {
        /// <summary>A Session was started.</summary>
        public const string Succeeded = Results.Succeeded;

        /// <summary>Wrong credentials, unknown Email, a User who cannot sign in, or a wrong second factor.</summary>
        public const string Failed = Results.Failed;

        /// <summary>The User is locked out.</summary>
        public const string LockedOut = "locked_out";

        /// <summary>The first factor was correct; the User must complete a second factor.</summary>
        public const string PendingSecondFactor = "pending_second_factor";
    }

    /// <summary>
    ///     Values of <c>method</c> of <c>authora.sign_ins</c>: the first factor.
    /// </summary>
    public static class SignInMethods
    {
        /// <summary>Email and password.</summary>
        public const string Password = "password";

        /// <summary>An external identity provider.</summary>
        public const string External = "external";

        /// <summary>A code sent by email.</summary>
        public const string EmailCode = "email_code";

        /// <summary>A passkey alone.</summary>
        public const string Passkey = "passkey";
    }

    /// <summary>
    ///     Values of <c>method</c> of <c>authora.second_factors</c>.
    /// </summary>
    public static class SecondFactorMethods
    {
        /// <summary>A code of an authenticator app.</summary>
        public const string Totp = "totp";

        /// <summary>A recovery code.</summary>
        public const string RecoveryCode = "recovery_code";

        /// <summary>A passkey.</summary>
        public const string Passkey = "passkey";
    }

    /// <summary>
    ///     Values of <c>token_type</c> of <c>authora.tokens.issued</c>.
    /// </summary>
    public static class TokenTypes
    {
        /// <summary>An Access Token.</summary>
        public const string AccessToken = "access_token";

        /// <summary>A Refresh Token.</summary>
        public const string RefreshToken = "refresh_token";

        /// <summary>An ID Token.</summary>
        public const string IdToken = "id_token";
    }

    /// <summary>
    ///     Values of <c>format</c> of <c>authora.tokens.issued</c>.
    /// </summary>
    public static class TokenFormats
    {
        /// <summary>An opaque random value.</summary>
        public const string Opaque = "opaque";

        /// <summary>A signed JWT.</summary>
        public const string Jwt = "jwt";
    }

    /// <summary>
    ///     Values of <c>endpoint</c> of <c>authora.token.errors</c>.
    /// </summary>
    public static class Endpoints
    {
        /// <summary><c>POST /oauth/token</c>.</summary>
        public const string Token = "token";

        /// <summary><c>/oauth/authorize</c>.</summary>
        public const string Authorize = "authorize";

        /// <summary><c>POST /oauth/par</c>.</summary>
        public const string PushedAuthorization = "par";

        /// <summary><c>POST /oauth/introspect</c>.</summary>
        public const string Introspect = "introspect";

        /// <summary><c>POST /oauth/revoke</c>.</summary>
        public const string Revoke = "revoke";
    }

    /// <summary>
    ///     Values of <c>kind</c> of <c>authora.token.reuse_detected</c>.
    /// </summary>
    public static class ReuseKinds
    {
        /// <summary>An Authorization Code used a second time.</summary>
        public const string AuthorizationCode = "authorization_code";

        /// <summary>A rotated Refresh Token used again.</summary>
        public const string RefreshToken = "refresh_token";

        /// <summary>A DPoP proof sent again.</summary>
        public const string DpopProof = "dpop_proof";
    }

    /// <summary>
    ///     Values of <c>result</c> of <c>authora.backchannel_logout.deliveries</c>; each notification counts once per
    ///     run that processes it.
    /// </summary>
    public static class BackchannelLogoutResults
    {
        /// <summary>The Client accepted the Logout Token.</summary>
        public const string Delivered = "delivered";

        /// <summary>The attempt failed and will be retried.</summary>
        public const string Failed = "failed";

        /// <summary>Given up: too many attempts, too old, or the URI is no longer allowed.</summary>
        public const string GivenUp = "given_up";

        /// <summary>Dropped without sending, because the Client no longer has a Back-Channel Logout URI.</summary>
        public const string Dropped = "dropped";
    }

    /// <summary>
    ///     Values of <c>result</c> of <c>authora.webhook.deliveries</c>; a delivery counts once per attempt, and once more when it ends.
    /// </summary>
    public static class WebhookDeliveryResults
    {
        /// <summary>The receiver accepted the event with a 2xx status code.</summary>
        public const string Delivered = "delivered";

        /// <summary>The attempt failed and will be retried.</summary>
        public const string Failed = "failed";

        /// <summary>Given up: too many attempts, too old, the webhook is disabled, or the receiver answered 410 Gone.</summary>
        public const string GivenUp = "given_up";
    }

    /// <summary>
    ///     Values of <c>purpose</c> of <c>authora.email.sent</c>.
    /// </summary>
    public static class EmailPurposes
    {
        /// <summary>A password reset link.</summary>
        public const string PasswordReset = "password_reset";

        /// <summary>An email verification link.</summary>
        public const string EmailVerification = "email_verification";

        /// <summary>An invitation of a new User.</summary>
        public const string Invitation = "invitation";

        /// <summary>The notice that the password was changed.</summary>
        public const string PasswordChanged = "password_changed";

        /// <summary>The notice that the password was reset.</summary>
        public const string PasswordWasReset = "password_was_reset";

        /// <summary>The notice to the old address that the Email was changed.</summary>
        public const string EmailChanged = "email_changed";

        /// <summary>A code to sign in.</summary>
        public const string SignInCode = "sign_in_code";

        /// <summary>A link to confirm a self-registration.</summary>
        public const string Registration = "registration";

        /// <summary>The notice to a registration's address that an account with it exists already.</summary>
        public const string AlreadyRegistered = "already_registered";

        /// <summary>The notice that an administrator approved a self-registered account.</summary>
        public const string AccountApproved = "account_approved";

        /// <summary>A test email an administrator sent to themselves from the email templates.</summary>
        public const string Test = "test";

        /// <summary>An email not created from one of the templates.</summary>
        public const string Other = "other";
    }

    /// <summary>
    ///     The value of a gauge, read from the database at most once per <see cref="GaugeRefreshInterval"/> and in the
    ///     background, because the callbacks of observable instruments are synchronous.
    /// </summary>
    internal sealed class CachedGauge(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger logger,
        string name,
        Func<IServiceProvider, DateTime, CancellationToken, Task<long>> read)
    {
        // The last value and when it was read, swapped as one, so the callback never sees a torn pair.
        private GaugeState? _state;

        private int _refreshing;

        /// <summary>
        ///     Returns the last value, if any, and starts a new read if it is stale. The first collection after startup
        ///     reports nothing.
        /// </summary>
        public IEnumerable<Measurement<long>> Observe()
        {
            var state = Volatile.Read(ref _state);
            var now = timeProvider.GetUtcNow();

            if ((state is null || now - state.ReadAt >= GaugeRefreshInterval)
                && Interlocked.CompareExchange(ref _refreshing, 1, 0) == 0)
            {
                _ = Task.Run(() => RefreshAsync(now));
            }

            return state?.Value is { } value ? [new Measurement<long>(value)] : [];
        }

        private async Task RefreshAsync(DateTimeOffset now)
        {
            long? value = null;

            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                await using var scope = scopeFactory.CreateAsyncScope();

                value = await read(scope.ServiceProvider, now.UtcDateTime, timeout.Token);
            }
            catch (ObjectDisposedException)
            {
                // The host is shutting down.
            }
            catch (Exception exception) when (exception is not ObjectDisposedException)
            {
                // E.g. the database is unavailable: the gauge reports nothing until the next read succeeds.
                logger.GaugeReadFailed(name, exception);
            }
            finally
            {
                Volatile.Write(ref _state, new GaugeState(value, now));
                Volatile.Write(ref _refreshing, 0);
            }
        }

        private sealed record GaugeState(long? Value, DateTimeOffset ReadAt);
    }
}
