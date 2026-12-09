// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Users.SetPassword;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.Users.Create;

/// <summary>
///     The Service to create a new User.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to create a new User.</param>
/// <param name="passwordHasher">The hasher for the initial password.</param>
/// <param name="emailVerificationSender">Sends the new User a link to confirm their Email.</param>
/// <param name="invitationSender">Invites a User created without a password.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="policyRepository">The repository of the sign-in policy.</param>
public sealed class CreateUserService(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    EmailVerificationSender emailVerificationSender,
    InvitationSender invitationSender,
    ISignInPolicyRepository policyRepository,
    IAuditLog auditLog)
{
    /// <summary>
    ///     Creates a new User. With an initial password, a verification link is sent in the background if
    ///     <see cref="EmailVerificationSender.ShouldSendAutomatically"/> allows it. Without one, the User is invited by
    ///     email to choose it, which also verifies the Email.
    /// </summary>
    /// <param name="request">The request to create the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The Id of the created User and whether the invitation was sent.</returns>
    /// <exception cref="ConflictException">Thrown when the Email is already used by another User.</exception>
    /// <exception cref="DomainValidationException">Thrown when a value is invalid, the password does not follow the <see cref="PasswordPolicy"/>, or it is missing and email delivery is not configured.</exception>
    public async Task<CreateUserResponse> ExecuteAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Password is not null)
        {
            PasswordPolicy.ThrowIfInvalid(request.Password, nameof(request));

            if (!(await policyRepository.GetCurrent(cancellationToken)).PasswordEnabled)
            {
                throw new DomainValidationException("Sign-in with a password is turned off. Leave the password out to invite the User by email.");
            }
        }
        else if (!invitationSender.IsAvailable)
        {
            throw new DomainValidationException("Enter a password. Inviting the User by email instead needs email delivery, which is not configured.");
        }

        // Checked before hashing, so a conflicting request does not pay for the hash.
        if (await userRepository.EmailExists(User.Normalize(request.Email), cancellationToken))
        {
            throw new ConflictException("The Email is already used by another User.");
        }

        var user = request.Password is null
            ? User.CreateWithoutPassword(request.Email, request.FirstName, request.LastName)
            : User.Create(request.Email, request.FirstName, request.LastName, passwordHasher.Hash(request.Password));

        auditLog.Record(AuditEntry.ForUser(AuditEventTypes.Users.Created, user.Id, request.Password is null ? "Invited by email" : null));

        await userRepository.CreateUser(user, cancellationToken);

        // The tokens of both links refer to the User, so they are issued after the User is saved.
        if (request.Password is null)
        {
            var invitation = await invitationSender.PrepareAsync(user, cancellationToken);

            return new CreateUserResponse(user.Id, await invitationSender.TrySendAsync(user, invitation, cancellationToken));
        }

        if (emailVerificationSender.ShouldSendAutomatically(user))
        {
            var message = await emailVerificationSender.PrepareAsync(user, cancellationToken);

            await emailVerificationSender.QueueAsync(user, message, "the User was created", cancellationToken);
        }

        return new CreateUserResponse(user.Id, InvitationSent: null);
    }
}
