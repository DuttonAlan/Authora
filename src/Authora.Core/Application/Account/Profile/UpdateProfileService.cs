// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Account.Profile;

/// <summary>
///     The Service for a signed-in User to change their own First and Last Name.
/// </summary>
/// <remarks>
///     The name is not used to sign in, so the Session is enough. Applications get the new name with the next ID Token
///     or UserInfo request.
/// </remarks>
/// <param name="userRepository">An Instance of a IUserRepository to change the User.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class UpdateProfileService(
    IUserRepository userRepository,
    IAuditLog auditLog,
    ILogger<UpdateProfileService> logger)
{
    /// <summary>
    ///     Sets the First and Last Name of the User.
    /// </summary>
    /// <param name="userId">Id of the signed-in User.</param>
    /// <param name="request">The new names.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if a name changed, <see langword="false"/> if both stayed the same.</returns>
    /// <exception cref="NotFoundException">Thrown when the User does not exist.</exception>
    /// <exception cref="ConflictException">Thrown when the User is deleted, or was changed by another request at the same time.</exception>
    /// <exception cref="DomainValidationException">Thrown when a name is empty or too long.</exception>
    public async Task<bool> ExecuteAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userRepository.GetUserById(userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        if (!user.CanSignIn)
        {
            throw new ConflictException("The User can no longer sign in.");
        }

        var oldFirstName = user.FirstName;
        var oldLastName = user.LastName;

        user.SetFirstName(request.FirstName);
        user.SetLastName(request.LastName);

        string?[] fields =
        [
            user.FirstName == oldFirstName ? null : "First Name",
            user.LastName == oldLastName ? null : "Last Name"
        ];
        var changedFields = fields.OfType<string>().ToList();

        if (changedFields.Count == 0)
        {
            return false;
        }

        auditLog.Record(AuditEntry.ForUser(AuditEventTypes.Account.ProfileUpdated, user.Id, $"Fields: {string.Join(", ", changedFields)}"));

        await userRepository.SaveChangesAsync(cancellationToken);

        logger.ProfileUpdated(user.Id);

        return true;
    }
}

/// <summary>
///     The new names of a User.
/// </summary>
/// <param name="FirstName">The new First Name.</param>
/// <param name="LastName">The new Last Name.</param>
public sealed record UpdateProfileRequest(string FirstName, string LastName);
