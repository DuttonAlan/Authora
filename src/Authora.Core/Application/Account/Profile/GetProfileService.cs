// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Exceptions;

namespace Authora.Core.Application.Account.Profile;

/// <summary>
///     The Service for the account page of a signed-in User: their name and Email as they can change them.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to load the User.</param>
public sealed class GetProfileService(IUserRepository userRepository)
{
    /// <summary>
    ///     Gets the profile of the User.
    /// </summary>
    /// <param name="userId">Id of the signed-in User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The name, Email and how the User signs in.</returns>
    /// <exception cref="NotFoundException">Thrown when the User does not exist.</exception>
    public async Task<ProfileResponse> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetUserById(userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        return new ProfileResponse(
            user.FirstName,
            user.LastName,
            user.Email,
            user.EmailVerifiedAt,
            user.HasPassword,
            user.CreatedAt,
            user.Locale);
    }
}

/// <summary>
///     The profile of a User, as the account page shows it.
/// </summary>
/// <param name="FirstName">First Name of the User.</param>
/// <param name="LastName">Last Name of the User.</param>
/// <param name="Email">Email of the User.</param>
/// <param name="EmailVerifiedAt">When the User confirmed the Email (UTC), or null if not yet.</param>
/// <param name="HasPassword">Whether the User has a password, which a change of the Email needs.</param>
/// <param name="CreatedAt">When the User was created (UTC).</param>
/// <param name="Locale">The language the User chose, e.g. <c>de</c>, or null.</param>
public sealed record ProfileResponse(
    string FirstName,
    string LastName,
    string Email,
    DateTime? EmailVerifiedAt,
    bool HasPassword,
    DateTime CreatedAt,
    string? Locale);
