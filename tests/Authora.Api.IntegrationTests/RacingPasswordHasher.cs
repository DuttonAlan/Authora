// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Counts a failed sign-in of the User while a new password is hashed, like a stranger who tries to sign in at the
///     same moment. The User then changed since the request loaded them.
/// </summary>
/// <param name="services">The services of the host.</param>
/// <param name="userId">Id of the User.</param>
internal sealed class RacingPasswordHasher(IServiceProvider services, Guid userId) : IPasswordHasher
{
    /// <inheritdoc/>
    public string Hash(string password)
    {
        using var scope = services.CreateScope();

        scope.ServiceProvider.GetRequiredService<IUserRepository>()
            .RecordFailedSignIn(userId, DateTime.UtcNow, 10, TimeSpan.FromMinutes(1))
            .GetAwaiter()
            .GetResult();

        return scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(password);
    }

    /// <inheritdoc/>
    public PasswordVerification Verify(string passwordHash, string password) => PasswordVerification.Failed;
}
