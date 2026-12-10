// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Registration.Request;

/// <summary>
///     A self-registration, waiting in the <see cref="Abstractions.IRegistrationRequestQueue"/>.
/// </summary>
/// <param name="Email">The address entered on the page.</param>
/// <param name="FirstName">The First Name entered on the page.</param>
/// <param name="LastName">The Last Name entered on the page.</param>
/// <param name="ReturnUrl">A local URL to continue at after the registration, already checked by the page, or null.</param>
/// <param name="Language">The language of the registration page, e.g. <c>de</c>, or null.</param>
public sealed record QueuedRegistrationRequest(string Email, string FirstName, string LastName, string? ReturnUrl, string? Language = null);
