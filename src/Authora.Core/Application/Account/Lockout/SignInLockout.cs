// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;
using Authora.Core.Telemetry;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Account.Lockout;

/// <summary>
///     Locks a User out after too many wrong passwords or second factors. A browser in which the User signed in before
///     has a counter of its own; all other browsers share the counter of the User. So anyone who knows an Email can lock
///     out unknown browsers, but not the ones the User normally uses.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to count failures in unknown browsers.</param>
/// <param name="deviceRepository">An Instance of a IKnownDeviceRepository to count failures in known browsers.</param>
/// <param name="deviceAccessor">Identifies the browser of the request.</param>
/// <param name="secretGenerator">The generator of the tokens of new browsers.</param>
/// <param name="secretHasher">The hasher to look up and store the tokens.</param>
/// <param name="options">The sign-in settings with the number of attempts and the duration.</param>
/// <param name="auditLog">The audit log to record lockouts.</param>
/// <param name="metrics">Counts lockouts.</param>
/// <param name="logger">The Logger to record lockouts.</param>
public sealed class SignInLockout(
    IUserRepository userRepository,
    IKnownDeviceRepository deviceRepository,
    ISignInDeviceAccessor deviceAccessor,
    ISecretGenerator secretGenerator,
    ISecretHasher secretHasher,
    IOptions<SignInOptions> options,
    IAuditLog auditLog,
    AuthoraMetrics metrics,
    ILogger<SignInLockout> logger)
{
    // Longer than every token Authora issues.
    private const int MaxTokenLength = 256;

    /// <summary>
    ///     Checks whether the User is locked out in the browser of the request.
    /// </summary>
    /// <param name="user">The User.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if no attempt is accepted right now.</returns>
    public async Task<bool> IsLockedOutAsync(User user, DateTime now, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var device = await FindDeviceAsync(user.Id, now, cancellationToken);

        return device?.IsLockedOut(now) ?? user.IsLockedOut(now);
    }

    /// <summary>
    ///     Counts a wrong password or second factor.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>When the lockout in the browser of the request ends. Later than <paramref name="now"/> if it is locked out.</returns>
    public async Task<DateTime?> RecordFailureAsync(Guid userId, DateTime now, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;

        return await FindDeviceAsync(userId, now, cancellationToken) is { } device
            ? await deviceRepository.RecordFailure(device.Id, now, settings.MaxFailedAttempts, settings.LockoutDuration, cancellationToken)
            : await userRepository.RecordFailedSignIn(userId, now, settings.MaxFailedAttempts, settings.LockoutDuration, cancellationToken);
    }

    /// <summary>
    ///     Logs, counts and audits the lockout if the failure counted by <see cref="RecordFailureAsync"/> caused one.
    ///     Call it after recording the failure itself, so the audit log shows them in this order.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="lockoutEndAt">The result of <see cref="RecordFailureAsync"/>.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the User is locked out in the browser of the request.</returns>
    public async Task<bool> ReportLockoutAsync(Guid userId, DateTime? lockoutEndAt, DateTime now, CancellationToken cancellationToken = default)
    {
        if (lockoutEndAt is not { } endAt || endAt <= now)
        {
            return false;
        }

        logger.LockedOut(userId, endAt);
        metrics.Lockout();

        await auditLog.RecordNowAsync(
            AuditEntry.ForUser(AuditEventTypes.Account.LockedOut, userId, $"Until {endAt:O}"),
            cancellationToken);

        return true;
    }

    /// <summary>
    ///     Remembers the browser of the request after a completed sign-in or step-up, and resets its failed attempts.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the browser is remembered.</returns>
    public async Task RememberDeviceAsync(Guid userId, DateTime now, CancellationToken cancellationToken = default)
    {
        // A token Authora issued is kept, so the other Users of the browser stay known as well.
        var token = ReadToken();

        if (token is null || !await deviceRepository.TokenExists(secretHasher.Hash(token), now, cancellationToken))
        {
            token = secretGenerator.Generate();
        }

        await deviceRepository.Remember(userId, secretHasher.Hash(token), now + KnownDevice.Lifetime, cancellationToken);
        deviceAccessor.Remember(token, KnownDevice.Lifetime);
    }

    /// <summary>
    ///     Checks whether the User signed in before in the browser of the current request.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="now">The current time in UTC.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the browser is known.</returns>
    public async Task<bool> IsKnownDeviceAsync(Guid userId, DateTime now, CancellationToken cancellationToken = default)
        => await FindDeviceAsync(userId, now, cancellationToken) is not null;

    private async Task<KnownDevice?> FindDeviceAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        return ReadToken() is { } token
            ? await deviceRepository.Find(userId, secretHasher.Hash(token), now, cancellationToken)
            : null;
    }

    private string? ReadToken()
    {
        return deviceAccessor.Token is { Length: > 0 and <= MaxTokenLength } token ? token : null;
    }
}
