// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Text.Json;

using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Represents an authorization request a Client pushed to the pushed authorization request endpoint (RFC 9126),
///     which the browser then only references with its <c>request_uri</c>.
/// </summary>
/// <remarks>
///     <para>
///         The <c>request_uri</c> is a random value without any readable content, and only its hash is stored. The
///         parameters passed the same checks as a request to the /authorize endpoint when they were pushed, and are
///         checked again on every use, because the Client may have changed in the meantime.
///     </para>
///     <para>
///         The reference must be used for the first time before <see cref="ExpiresAt"/>. The first use starts the
///         interaction with the User, which may take longer than the short lifetime (sign-in, second factor,
///         consent), so it may last until <see cref="InteractionLifetime"/> after it started. The request is consumed
///         once the authorization response (code or error) is sent, and can only be used for one response.
///     </para>
/// </remarks>
public sealed class PushedAuthorizationRequest
{
    /// <summary>
    ///     The prefix of every <c>request_uri</c> Authora issues (RFC 9126, Section 2.2).
    /// </summary>
    public const string RequestUriPrefix = "urn:ietf:params:oauth:request_uri:";

    /// <summary>
    ///     Longest allowed lifetime of a pushed request until its first use.
    /// </summary>
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     How long the User has after the first use of the reference to complete sign-in, second factor and consent.
    /// </summary>
    public static readonly TimeSpan InteractionLifetime = TimeSpan.FromMinutes(30);

    /// <summary>
    ///     Most characters all names and values of the parameters may have together, about what fits into the URL of
    ///     an authorization request that is not pushed.
    /// </summary>
    public const int MaxParametersLength = 8192;

    /// <summary>
    ///     The parsed <see cref="Parameters"/>, read on first use.
    /// </summary>
    private Dictionary<string, List<string>>? _values;

    /// <summary>
    ///     Used by EF Core to materialize a pushed authorization request from the database.
    /// </summary>
    private PushedAuthorizationRequest()
    {
    }

    /// <summary>
    ///     Id of the pushed authorization request.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Hash of the <c>request_uri</c>. The plain-text value is only sent to the Client and never stored.
    /// </summary>
    public SecretHash RequestUriHash { get; private set; } = null!;

    /// <summary>
    ///     Id of the <see cref="Client"/> that pushed the request. Only this Client may use the reference.
    /// </summary>
    public Guid ClientId { get; private set; }

    /// <summary>
    ///     The parameters of the authorization request as a JSON object, each name with the list of its values, e.g.
    ///     <c>{"scope":["openid"],"resource":["https://a.example","https://b.example"]}</c>. Read them with
    ///     <see cref="GetValues(string)"/>.
    /// </summary>
    public string Parameters { get; private set; } = null!;

    /// <summary>
    ///     Point in time (UTC) when the request was pushed.
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when the request expires: <see cref="CreatedAt"/> plus its lifetime until the first
    ///     use, and from the first use on <see cref="InteractionStartedAt"/> plus <see cref="InteractionLifetime"/>.
    /// </summary>
    public DateTime ExpiresAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) of the first use of the reference at the /authorize endpoint, or <see langword="null"/>
    ///     if it was not used yet.
    /// </summary>
    public DateTime? InteractionStartedAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when the authorization response was sent, or <see langword="null"/> if it was not sent
    ///     yet. Set atomically in the database, so only one response is sent even for concurrent requests.
    /// </summary>
    public DateTime? ConsumedAt { get; private set; }

    /// <summary>
    ///     Counts the characters of all names and values of the parameters, see <see cref="MaxParametersLength"/>.
    /// </summary>
    /// <param name="parameters">The parameters, each name with its values.</param>
    /// <returns>The number of characters.</returns>
    public static int CountParameterLength(IEnumerable<KeyValuePair<string, string>> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        return parameters.Sum(parameter => parameter.Key.Length + parameter.Value.Length);
    }

    /// <summary>
    ///     Creates a new pushed authorization request.
    /// </summary>
    /// <param name="requestUriHash">The hash of the <c>request_uri</c>.</param>
    /// <param name="client">The Client that pushed the request.</param>
    /// <param name="parameters">The validated parameters, in order. A name may occur more than once, e.g. <c>resource</c>.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="lifetime">How long the reference may wait for its first use, at most <see cref="MaxLifetime"/>.</param>
    /// <returns>The created pushed authorization request.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when a value is missing or invalid, or the parameters are longer than <see cref="MaxParametersLength"/>.
    /// </exception>
    public static PushedAuthorizationRequest Create(
        SecretHash requestUriHash,
        Client client,
        IReadOnlyList<KeyValuePair<string, string>> parameters,
        DateTime now,
        TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(requestUriHash);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(CountParameterLength(parameters), MaxParametersLength, nameof(parameters));
        UtcGuard.EnsureUtc(now);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(lifetime, MaxLifetime);

        var values = parameters
            .GroupBy(parameter => parameter.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(parameter => parameter.Value).ToList(), StringComparer.Ordinal);

        return new PushedAuthorizationRequest
        {
            RequestUriHash = requestUriHash,
            ClientId = client.Id,
            Parameters = JsonSerializer.Serialize(values),
            CreatedAt = now,
            ExpiresAt = now + lifetime
        };
    }

    /// <summary>
    ///     Gets all values of a parameter.
    /// </summary>
    /// <param name="name">The name of the parameter, e.g. <c>scope</c>.</param>
    /// <returns>The values in the order they were sent, or an empty list if the parameter was not sent.</returns>
    public IReadOnlyList<string> GetValues(string name)
    {
        _values ??= JsonSerializer.Deserialize<Dictionary<string, List<string>>>(Parameters) ?? [];

        return _values.TryGetValue(name, out var list) ? list : [];
    }

    /// <summary>
    ///     Checks whether the reference can still be used: it has neither expired nor been consumed.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns><see langword="true"/> if the reference can be used.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="now"/> is not in UTC.</exception>
    public bool IsUsable(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        return ConsumedAt is null && ExpiresAt > now;
    }
}
