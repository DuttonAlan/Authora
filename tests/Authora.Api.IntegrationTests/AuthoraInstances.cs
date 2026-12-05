// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Two instances of the Api against one PostgreSQL container, with the same signing keys and one shared Data
///     Protection key directory, like several instances behind a load balancer without sticky sessions. Both start at
///     the same time against a migrated, empty database, so they seed it concurrently.
/// </summary>
public sealed class AuthoraInstances : IAsyncLifetime
{
    /// <summary>
    ///     Creates the instances; <see cref="InitializeAsync"/> starts them.
    /// </summary>
    public AuthoraInstances()
    {
        First = new AuthoraApiFactory();
        Second = new AuthoraApiFactory(First);
    }

    /// <summary>
    ///     The first instance, which owns the database and the key directory.
    /// </summary>
    public AuthoraApiFactory First { get; }

    /// <summary>
    ///     The second instance.
    /// </summary>
    public AuthoraApiFactory Second { get; }

    /// <summary>
    ///     Both instances, the first one first.
    /// </summary>
    public IReadOnlyList<AuthoraApiFactory> All => [First, Second];

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        // The container, the migrations and the key files.
        await First.InitializeAsync();

        // Starting a host runs the seeding and the startup of the hosted services, here at the same time.
        await Task.WhenAll(Task.Run(() => First.Server), Task.Run(() => Second.Server));
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        // The second one first: the first one removes the shared database and keys.
        await Second.DisposeAsync();
        await First.DisposeAsync();
    }
}
