// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Auditing;
using Authora.Infrastructure.Cleanup;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Webhooks;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Runs Authora as the restricted database user of <c>docs/how-to/deploy-to-production.md</c>, set up with an older
///     version and then upgraded. All other tests connect as the owner of the database, who may do everything.
/// </summary>
public sealed class RestrictedDatabaseUserTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Database = "authora_restricted";

    private const string Password = "restricted-password";

    // The last migration of version 0.5.0. Tables of later migrations only get the default privileges.
    private const string InstalledMigration = "BrandingVisibility";

    // The statements of the guide. Change both together.
    private const string Grants = """
        GRANT USAGE ON SCHEMA identity, auth, audit TO authora_app;
        GRANT SELECT ON public."__EFMigrationsHistory" TO authora_app;

        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA identity, auth TO authora_app;
        GRANT SELECT, INSERT, DELETE ON ALL TABLES IN SCHEMA audit TO authora_app;

        ALTER DEFAULT PRIVILEGES IN SCHEMA identity, auth GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO authora_app;
        ALTER DEFAULT PRIVILEGES IN SCHEMA audit GRANT SELECT, INSERT, DELETE ON TABLES TO authora_app;
        """;

    [Fact]
    public async Task UpgradedInstallation_DeliversWebhooksAndCannotChangeAuditEvents()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var restricted = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Database", CreateUpgradedDatabase()));

        // Starts the host, which seeds the database.
        await using var scope = restricted.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<AuthoraContext>();

        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var secret = $"whsec_{Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))}";
        var protectedSecret = services.GetRequiredService<IWebhookSecretProtector>().Protect(secret);

        context.Webhooks.Add(Webhook.Create("SIEM", url, ["restricted.event"], outcome: null, protectedSecret, DateTime.UtcNow));
        await context.SaveChangesAsync(cancellationToken);

        await services.GetRequiredService<IAuditLog>().RecordNowAsync(new AuditEntry("restricted.event"), cancellationToken);
        await services.GetRequiredService<WebhookFanOut>().FanOutDueAsync(cancellationToken);
        await services.GetRequiredService<WebhookDeliverer>().DeliverDueAsync(DateTime.UtcNow, cancellationToken);

        Assert.Single(factory.WebhookReceiver.ReceivedFor(url));
        Assert.Empty(await context.WebhookOutboxEntries.ToListAsync(cancellationToken));

        await services.GetRequiredService<AuditChainSealer>().SealAsync(cancellationToken);

        // Far in the future, so the audit events and their links are deleted too.
        Assert.True(await services.GetRequiredService<ExpiredDataCleaner>().CleanAsync(DateTime.UtcNow.AddYears(2), cancellationToken));

        foreach (var sql in new[] { "UPDATE audit.events SET \"Details\" = 'changed'", "UPDATE audit.chain SET \"Hash\" = 'changed'" })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(sql, cancellationToken));

            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
        }
    }

    private string CreateUpgradedDatabase()
    {
        var owner = new NpgsqlConnectionStringBuilder(factory.ConnectionString);

        Execute(owner.ConnectionString, $"CREATE ROLE authora_app LOGIN PASSWORD '{Password}'");
        Execute(owner.ConnectionString, $"CREATE DATABASE {Database}");

        owner.Database = Database;

        using (var context = new AuthoraContext(new DbContextOptionsBuilder<AuthoraContext>().UseNpgsql(owner.ConnectionString).Options))
        {
            context.GetService<IMigrator>().Migrate(InstalledMigration);
            Execute(owner.ConnectionString, Grants);
            context.Database.Migrate();
        }

        return new NpgsqlConnectionStringBuilder(owner.ConnectionString) { Username = "authora_app", Password = Password }.ConnectionString;
    }

    private static void Execute(string connectionString, string sql)
    {
        using var connection = new NpgsqlConnection(connectionString);
        connection.Open();

        using var command = new NpgsqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }
}
