// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Diagnostics;

namespace Authora.Core.Telemetry;

/// <summary>
///     The <see cref="System.Diagnostics.ActivitySource"/> of Authora's own spans, and the names of its spans and
///     attributes. Plain <c>System.Diagnostics</c>: the OpenTelemetry SDK, wired in Authora.Api, exports them only when
///     <c>Authora:Telemetry:Enabled</c> is set; without a listener, starting a span costs next to nothing.
/// </summary>
/// <remarks>
///     Spans never carry personal data: no User Ids, Emails, IP addresses, Client Secrets, codes or tokens. Client Ids
///     are allowed as attributes, see <see cref="Attributes.ClientId"/>.
/// </remarks>
public static class AuthoraTelemetry
{
    /// <summary>
    ///     Name of the <see cref="System.Diagnostics.ActivitySource"/> and of the Meter (see <see cref="AuthoraMetrics"/>).
    /// </summary>
    public const string Name = "Authora";

    /// <summary>
    ///     The source of Authora's own spans.
    /// </summary>
    public static readonly ActivitySource ActivitySource = new(Name, Version);

    /// <summary>
    ///     The version of Authora, the version of the source and of the Meter.
    /// </summary>
    public static string? Version => typeof(AuthoraTelemetry).Assembly.GetName().Version?.ToString(3);

    /// <summary>
    ///     Starts a span of Authora, or returns null if nobody listens or it is not sampled.
    /// </summary>
    /// <param name="name">The name of the span, one of <see cref="Spans"/>.</param>
    /// <returns>The started span, or null.</returns>
    public static Activity? StartActivity(string name)
    {
        return ActivitySource.StartActivity(name, ActivityKind.Internal);
    }

    /// <summary>
    ///     Records the result of a span, from a small fixed set such as <c>succeeded</c> or <c>failed</c>.
    /// </summary>
    /// <param name="activity">The span, or null.</param>
    /// <param name="result">The result.</param>
    public static void SetResult(this Activity? activity, string result)
    {
        activity?.SetTag(Attributes.Result, result);
    }

    /// <summary>
    ///     Records an OAuth error code (e.g. <c>invalid_grant</c>) on a span and marks it as failed. Never the
    ///     <c>error_description</c>, which can name Users or Clients.
    /// </summary>
    /// <param name="activity">The span, or null.</param>
    /// <param name="error">The OAuth error code.</param>
    public static void SetOAuthError(this Activity? activity, string error)
    {
        if (activity is null)
        {
            return;
        }

        activity.SetTag(Attributes.OAuthError, error);
        activity.SetStatus(ActivityStatusCode.Error, error);
    }

    /// <summary>
    ///     Names of Authora's spans.
    /// </summary>
    public static class Spans
    {
        /// <summary>
        ///     A request to the token endpoint, <c>POST /oauth/token</c>.
        /// </summary>
        public const string IssueToken = "IssueToken";

        /// <summary>
        ///     A request to the authorization endpoint, <c>/oauth/authorize</c>.
        /// </summary>
        public const string Authorize = "Authorize";

        /// <summary>
        ///     A sign-in with Email and password.
        /// </summary>
        public const string SignIn = "SignIn";

        /// <summary>
        ///     The completion of a pending sign-in or a step-up with a second factor.
        /// </summary>
        public const string CompleteSignIn = "CompleteSignIn";

        /// <summary>
        ///     The return from an external identity provider (sign-in or link).
        /// </summary>
        public const string ExternalSignInCallback = "ExternalSignInCallback";

        /// <summary>
        ///     The delivery of one Logout Token to a Client's Back-Channel Logout URI.
        /// </summary>
        public const string BackchannelLogoutDelivery = "BackchannelLogoutDelivery";

        /// <summary>
        ///     The sealing of a batch of audit events into the hash chain.
        /// </summary>
        public const string AuditChainSeal = "AuditChainSeal";

        /// <summary>
        ///     A run of the cleanup of expired data.
        /// </summary>
        public const string ExpiredDataCleanup = "ExpiredDataCleanup";
    }

    /// <summary>
    ///     Names of the attributes of Authora's spans.
    /// </summary>
    public static class Attributes
    {
        /// <summary>
        ///     The Id of the Client (a GUID), once it is known to exist. Not personal data, but of unbounded
        ///     cardinality, so it is never a metric tag.
        /// </summary>
        public const string ClientId = "oauth.client_id";

        /// <summary>
        ///     The grant type of a token request, only if it is one Authora supports.
        /// </summary>
        public const string GrantType = "oauth.grant_type";

        /// <summary>
        ///     The OAuth error code of a failed request, e.g. <c>invalid_grant</c>.
        /// </summary>
        public const string OAuthError = "oauth.error";

        /// <summary>
        ///     The result of the operation, from a small fixed set per span.
        /// </summary>
        public const string Result = "authora.result";

        /// <summary>
        ///     How the User signed in: <c>password</c> or <c>external</c>.
        /// </summary>
        public const string SignInMethod = "authora.sign_in.method";

        /// <summary>
        ///     The number of audit events sealed by a run.
        /// </summary>
        public const string SealedEvents = "authora.audit.sealed_events";
    }
}
