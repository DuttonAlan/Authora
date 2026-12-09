// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Represents how Users sign in: which first steps are offered and when a second step is needed. There is at most
///     one; without it, the defaults apply (password only, a second step for Users who set one up).
/// </summary>
/// <remarks>
///     External identity providers are not part of it: each is turned on and off on its own.
/// </remarks>
public sealed class SignInPolicy
{
    /// <summary>
    ///     The Id of the only policy.
    /// </summary>
    public static readonly Guid SingletonId = new("00000000-0000-0000-0000-000000000001");

    private SignInPolicy()
    {
    }

    /// <summary>
    ///     The fixed Id.
    /// </summary>
    public Guid Id { get; private set; } = SingletonId;

    /// <summary>
    ///     Whether Users sign in with their Email and password.
    /// </summary>
    public bool PasswordEnabled { get; private set; } = true;

    /// <summary>
    ///     Whether Users sign in with a code sent to their verified Email instead of a password.
    /// </summary>
    public bool EmailCodeEnabled { get; private set; }

    /// <summary>
    ///     Whether Users sign in with a passkey alone. It counts as both steps, because the device also checks a PIN,
    ///     fingerprint or face.
    /// </summary>
    public bool PasskeyEnabled { get; private set; }

    /// <summary>
    ///     Whether every User needs multi-factor authentication to sign in to an application. Users without a second
    ///     factor set one up.
    /// </summary>
    public bool RequireMfa { get; private set; }

    /// <summary>
    ///     Whether Users without an authenticator app or passkey enter a code sent to their Email after the password.
    ///     It does not count as multi-factor authentication: whoever controls the mailbox can also reset the password.
    /// </summary>
    public bool EmailCodeAfterPassword { get; private set; }

    /// <summary>
    ///     Date and time of creation in UTC.
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    ///     Date and time of the last change in UTC.
    /// </summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>
    ///     Whether Authora itself offers a way to sign in. Without one, only external identity providers are left.
    /// </summary>
    public bool HasOwnMethod => PasswordEnabled || EmailCodeEnabled || PasskeyEnabled;

    /// <summary>
    ///     Creates the policy that applies until another one is saved.
    /// </summary>
    /// <returns>The default policy.</returns>
    public static SignInPolicy CreateDefault() => new();

    /// <summary>
    ///     Replaces all settings.
    /// </summary>
    /// <param name="passwordEnabled">See <see cref="PasswordEnabled"/>.</param>
    /// <param name="emailCodeEnabled">See <see cref="EmailCodeEnabled"/>.</param>
    /// <param name="passkeyEnabled">See <see cref="PasskeyEnabled"/>.</param>
    /// <param name="requireMfa">See <see cref="RequireMfa"/>.</param>
    /// <param name="emailCodeAfterPassword">See <see cref="EmailCodeAfterPassword"/>.</param>
    /// <exception cref="DomainValidationException">Thrown when a code is to follow the password, but passwords are off.</exception>
    public void Update(bool passwordEnabled, bool emailCodeEnabled, bool passkeyEnabled, bool requireMfa, bool emailCodeAfterPassword)
    {
        if (emailCodeAfterPassword && !passwordEnabled)
        {
            throw new DomainValidationException(
                "A code by email after the password needs sign-in with a password.",
                nameof(emailCodeAfterPassword));
        }

        PasswordEnabled = passwordEnabled;
        EmailCodeEnabled = emailCodeEnabled;
        PasskeyEnabled = passkeyEnabled;
        RequireMfa = requireMfa;
        EmailCodeAfterPassword = emailCodeAfterPassword;
    }

    /// <summary>
    ///     Describes the settings for the audit log.
    /// </summary>
    /// <returns>The settings as text.</returns>
    public string Describe()
    {
        return $"Password {OnOff(PasswordEnabled)}, code by email {OnOff(EmailCodeEnabled)}, passkey {OnOff(PasskeyEnabled)}, "
            + $"multi-factor authentication for everyone {OnOff(RequireMfa)}, code by email after the password {OnOff(EmailCodeAfterPassword)}";
    }

    private static string OnOff(bool value) => value ? "on" : "off";
}
