// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Two instances of the Api that manage their signing keys themselves (<c>Authora:Oidc:KeyManagement</c>
///     Automatic), against one PostgreSQL container with one shared Data Protection key directory. Both start at the
///     same time against an empty database, so both run the first maintenance concurrently.
/// </summary>
public sealed class AutomaticKeysInstances : IAsyncLifetime
{
    /// <summary>
    ///     Creates the instances; <see cref="InitializeAsync"/> starts them.
    /// </summary>
    public AutomaticKeysInstances()
    {
        First = new AuthoraApiFactory { AutomaticKeys = true };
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
        await First.InitializeAsync();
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
