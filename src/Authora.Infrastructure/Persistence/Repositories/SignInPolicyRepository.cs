// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the policy.</param>
public sealed class SignInPolicyRepository(AuthoraContext context) : ISignInPolicyRepository
{
    /// <inheritdoc/>
    public async Task<SignInPolicy> GetCurrent(CancellationToken cancellationToken = default)
    {
        return await context.SignInPolicies
            .AsNoTracking()
            .FirstOrDefaultAsync(policy => policy.Id == SignInPolicy.SingletonId, cancellationToken)
            ?? SignInPolicy.CreateDefault();
    }

    /// <inheritdoc/>
    public async Task<SignInPolicy> GetForUpdate(CancellationToken cancellationToken = default)
    {
        var policy = await context.SignInPolicies
            .FirstOrDefaultAsync(policy => policy.Id == SignInPolicy.SingletonId, cancellationToken);

        return policy ?? context.SignInPolicies.Add(SignInPolicy.CreateDefault()).Entity;
    }

    /// <inheritdoc/>
    public async Task<bool> HasEnabledProvider(Guid? exceptProviderId = null, CancellationToken cancellationToken = default)
    {
        return await context.IdentityProviders
            .AnyAsync(provider => provider.IsEnabled && provider.Id != exceptProviderId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> CanUserSignIn(
        Guid userId,
        SignInPolicy policy,
        bool emailEnabled,
        Guid? exceptPasskeyId = null,
        Guid? exceptIdentityId = null,
        CancellationToken cancellationToken = default)
    {
        return await WithSignIn(policy, emailEnabled, exceptPasskeyId, exceptIdentityId)
            .AnyAsync(user => user.Id == userId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<int> CountUsersWithoutSignIn(SignInPolicy policy, bool emailEnabled, CancellationToken cancellationToken = default)
    {
        var withSignIn = WithSignIn(policy, emailEnabled, exceptPasskeyId: null, exceptIdentityId: null);

        return await context.Users
            .Where(user => user.State == UserState.Active || user.State == UserState.Inactive)
            // Same rule as User.IsInvitationPending.
            .Where(user => user.PasswordHash != null || user.LastLoginAt != null || user.IsSelfRegistered)
            .CountAsync(user => !withSignIn.Any(other => other.Id == user.Id), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<User> WithSignIn(SignInPolicy policy, bool emailEnabled, Guid? exceptPasskeyId, Guid? exceptIdentityId)
    {
        ArgumentNullException.ThrowIfNull(policy);

        var password = policy.PasswordEnabled;
        var emailCode = policy.EmailCodeEnabled && emailEnabled;
        var passkey = policy.PasskeyEnabled;

        return context.Users.Where(user =>
            (password && user.PasswordHash != null)
            || (emailCode && user.EmailVerifiedAt != null)
            || (passkey && context.Passkeys.Any(x => x.UserId == user.Id && x.CanSignIn && x.Id != exceptPasskeyId))
            || context.ExternalIdentities.Any(identity => identity.UserId == user.Id
                && identity.Id != exceptIdentityId
                && context.IdentityProviders.Any(provider => provider.Id == identity.ProviderId && provider.IsEnabled)));
    }
}
