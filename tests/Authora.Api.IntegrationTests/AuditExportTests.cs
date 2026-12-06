// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Audit.Chain;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Auditing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the export of the audit log: the NDJSON lines verify on their own and form a chain, unsealed events are
///     left out, the range and the Permission are enforced, and every export is audited.
/// </summary>
/// <remarks>
///     The tests share one database and run one after another. Background sealing runs every few seconds, so the tests
///     never assume whether an event is sealed yet, except after sealing it themselves.
/// </remarks>
/// <param name="factory">The Api under test.</param>
public sealed class AuditExportTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Format = "yyyy-MM-ddTHH:mm:ss.ffffffZ";

    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task Export_WritesSealedEvents_EachVerifiesAndTheyFormAChain()
    {
        var token = await CreateExporterTokenAsync();
        var type = $"test.export-{Guid.NewGuid():N}";

        await RecordAsync(type);
        await RecordAsync(type);
        await SealAsync();

        var export = await ExportAsync(token, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1), type: null);

        Assert.Equal(export.Events.Count, export.Trailer.GetProperty("count").GetInt64());

        foreach (var line in export.Events)
        {
            Assert.True(VerifyLine(line), $"The hash of sequence {line.GetProperty("sequence")} does not verify.");
        }

        // Consecutive sequences link: each previousHash is the hash of the line before.
        var previous = export.Events.Where(line => line.TryGetProperty("sequence", out _)).ToList();

        for (var i = 1; i < previous.Count; i++)
        {
            if (previous[i].GetProperty("sequence").GetInt64() == previous[i - 1].GetProperty("sequence").GetInt64() + 1)
            {
                Assert.Equal(previous[i - 1].GetProperty("hash").GetString(), previous[i].GetProperty("previousHash").GetString());
            }
        }

        var ours = export.Events.Where(line => line.GetProperty("type").GetString() == type).ToList();

        Assert.Equal(2, ours.Count);

        var trailer = export.Trailer;
        var sequences = export.Events.Select(line => line.GetProperty("sequence").GetInt64()).ToList();

        Assert.Equal(sequences.Min(), trailer.GetProperty("firstSequence").GetInt64());
        Assert.Equal(sequences.Max(), trailer.GetProperty("lastSequence").GetInt64());
        Assert.True(trailer.GetProperty("chainHead").GetProperty("sequence").GetInt64() >= sequences.Max());
    }

    [Fact]
    public async Task Export_NeverWritesAnUnsealedEvent_AndCountsIt()
    {
        var token = await CreateExporterTokenAsync();
        var type = $"test.unsealed-{Guid.NewGuid():N}";

        // Recorded and not sealed yet, unless the background sealing is faster than this test: either way the export
        // must not write it without a link, and must count it when it was not sealed.
        await RecordAsync(type);

        var export = await ExportAsync(token, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1), type: type);

        Assert.All(export.Events, line => Assert.True(line.TryGetProperty("sequence", out var sequence) && sequence.ValueKind == JsonValueKind.Number));

        // Either the event was sealed before the export, and is written, or it was not, and the trailer counts it.
        var written = export.Events.Count(line => line.GetProperty("type").GetString() == type);

        Assert.True(written == 1 || export.Trailer.GetProperty("unsealedEvents").GetInt64() >= 1);
    }

    [Fact]
    public async Task Export_WithType_WritesOnlyThatType()
    {
        var token = await CreateExporterTokenAsync();
        var type = $"test.filter-{Guid.NewGuid():N}";
        var other = $"test.other-{Guid.NewGuid():N}";

        await RecordAsync(type);
        await RecordAsync(other);
        await SealAsync();

        var export = await ExportAsync(token, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1), type);

        Assert.NotEmpty(export.Events);
        Assert.All(export.Events, line => Assert.Equal(type, line.GetProperty("type").GetString()));
        Assert.Equal(export.Events.Count, export.Trailer.GetProperty("count").GetInt64());
        Assert.Equal(type, export.Trailer.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Export_RangeLongerThan31Days_IsRejected()
    {
        var token = await CreateExporterTokenAsync();

        using var response = await SendAsync(
            HttpMethod.Get,
            $"/api/audit-events/export?from={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-40).ToString("O", CultureInfo.InvariantCulture))}" +
            $"&to={Uri.EscapeDataString(DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))}",
            token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Export_FromNotBeforeTo_IsRejected()
    {
        var token = await CreateExporterTokenAsync();
        var now = DateTimeOffset.UtcNow;

        using var response = await SendAsync(
            HttpMethod.Get,
            $"/api/audit-events/export?from={Uri.EscapeDataString(now.ToString("O", CultureInfo.InvariantCulture))}" +
            $"&to={Uri.EscapeDataString(now.AddMinutes(-1).ToString("O", CultureInfo.InvariantCulture))}",
            token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Export_NeedsTheExportPermission_NotOnlyReadAccess()
    {
        var token = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.Audit.Read), [AdminApiScope.Name]);

        using var response = await SendAsync(HttpMethod.Get, ExportUrl(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow), token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Export_IsRecordedAsAuditEvent()
    {
        var token = await CreateExporterTokenAsync();
        var type = $"test.recorded-{Guid.NewGuid():N}";

        await RecordAsync(type);
        await SealAsync();
        await ExportAsync(token, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1), type);

        var search = await SearchAsync(token, "audit.exported");

        Assert.Contains(search.GetProperty("items").EnumerateArray(), item =>
            item.GetProperty("details").GetString()!.Contains(type, StringComparison.Ordinal)
            && item.GetProperty("outcome").GetString() == "Succeeded");
    }

    private async Task<Export> ExportAsync(string token, DateTimeOffset from, DateTimeOffset to, string? type)
    {
        using var response = await SendAsync(HttpMethod.Get, ExportUrl(from, to, type), token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/x-ndjson", response.Content.Headers.ContentType?.MediaType);

        var lines = (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonDocument.Parse(line).RootElement.Clone())
            .ToList();

        var trailer = lines[^1];

        Assert.True(trailer.TryGetProperty("export", out var export), "The last line must be the trailer.");

        return new Export(lines.Take(lines.Count - 1).ToList(), export);
    }

    private static bool VerifyLine(JsonElement line)
    {
        var hash = AuditChainHash.Compute(
            line.GetProperty("sequence").GetInt64(),
            line.GetProperty("previousHash").GetString()!,
            Guid.Parse(line.GetProperty("id").GetString()!),
            DateTime.ParseExact(line.GetProperty("occurredAt").GetString()!, Format, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal),
            line.GetProperty("type").GetString()!,
            Enum.Parse<AuditOutcome>(line.GetProperty("outcome").GetString()!),
            ParseGuid(line, "actorUserId"),
            ParseGuid(line, "actorClientId"),
            ParseString(line, "ipAddress"),
            ParseString(line, "targetType"),
            ParseString(line, "targetId"),
            ParseString(line, "details"));

        return hash == line.GetProperty("hash").GetString();
    }

    private static Guid? ParseGuid(JsonElement line, string name)
    {
        return line.GetProperty(name).ValueKind == JsonValueKind.Null ? null : Guid.Parse(line.GetProperty(name).GetString()!);
    }

    private static string? ParseString(JsonElement line, string name)
    {
        return line.GetProperty(name).ValueKind == JsonValueKind.Null ? null : line.GetProperty(name).GetString();
    }

    private static string ExportUrl(DateTimeOffset from, DateTimeOffset to, string? type = null)
    {
        var url = $"/api/audit-events/export?from={Uri.EscapeDataString(from.ToString("O", CultureInfo.InvariantCulture))}"
            + $"&to={Uri.EscapeDataString(to.ToString("O", CultureInfo.InvariantCulture))}";

        return type is null ? url : url + $"&type={Uri.EscapeDataString(type)}";
    }

    private async Task<string> CreateExporterTokenAsync()
    {
        return await factory.IssueAccessTokenAsync(
            await factory.CreateUserAsync(PermissionNames.Audit.Export, PermissionNames.Audit.Read),
            [AdminApiScope.Name]);
    }

    private async Task<JsonElement> SearchAsync(string token, string type)
    {
        using var response = await SendAsync(HttpMethod.Get, $"/api/audit-events?type={Uri.EscapeDataString(type)}&pageSize=200", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();
    }

    private async Task RecordAsync(string type)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IAuditLog>()
            .RecordNowAsync(new AuditEntry(type, Details: "test"), TestContext.Current.CancellationToken);
    }

    private async Task SealAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AuditChainSealer>().SealAsync(TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string token)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     The lines of an export: the events in chain order, and the trailer.
    /// </summary>
    private sealed record Export(IReadOnlyList<JsonElement> Events, JsonElement Trailer);
}
