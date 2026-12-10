// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.SignInPolicies;

namespace Authora.Core.Application.Users.Get;

/// <summary>
///     The Service to get a User.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to get an User.</param>
/// <param name="deviceRepository">An Instance of a IKnownDeviceRepository to get lockouts in known browsers.</param>
/// <param name="signInMethodChecker">Checks whether the User has a way to sign in.</param>
public sealed class GetUserService(
    IUserRepository userRepository,
    IKnownDeviceRepository deviceRepository,
    SignInMethodChecker signInMethodChecker)
{
    /// <summary>
    ///     Gets a User based on the Id, including its directly assigned Roles.
    /// </summary>
    /// <param name="id">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The User, or null if the User does not exist.</returns>
    public async Task<GetUserResponse?> ExecuteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetUserById(id, cancellationToken);

        if (user is null)
        {
            return null;
        }

        var roles = user.Roles
            .OrderBy(role => role.Name, StringComparer.Ordinal)
            .Select(role => new UserRoleResponse(role.Id, role.Name, role.DisplayName))
            .ToList();

        // Also a lockout in one of the User's own browsers only, so an administrator sees it and can end it.
        var deviceLockoutEndAt = await deviceRepository.GetLockoutEnd(user.Id, cancellationToken);
        var lockoutEndAt = deviceLockoutEndAt > user.LockoutEndAt || user.LockoutEndAt is null ? deviceLockoutEndAt : user.LockoutEndAt;

        return new GetUserResponse(
            user.Id,
            user.Email,
            user.IsEmailVerified,
            user.EmailVerifiedAt,
            user.HasPassword,
            user.IsInvitationPending,
            await signInMethodChecker.CanSignInAsync(user.Id, cancellationToken: cancellationToken),
            user.FirstName,
            user.LastName,
            user.Locale,
            user.State,
            user.FailedLoginCount,
            lockoutEndAt,
            user.LastLoginAt,
            user.CreatedAt,
            user.ModifiedAt,
            roles);
    }
}
