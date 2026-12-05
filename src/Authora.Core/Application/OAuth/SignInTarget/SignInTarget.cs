// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.OAuth.SignInTarget;

/// <summary>
///     The application a User signs in to, shown on the sign-in page.
/// </summary>
/// <param name="ClientName">The Name of the Client, as an administrator set it.</param>
/// <param name="Origin">The origin of the registered Redirect URI the User returns to, e.g. https://notes.example.com, or null if it is not known yet.</param>
public sealed record SignInTarget(string ClientName, string? Origin);
