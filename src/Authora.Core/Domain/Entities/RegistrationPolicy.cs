// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Represents whether people can create their own account on the sign-in pages (self-registration). There is at
///     most one; without it, the defaults apply (registration off).
/// </summary>
/// <remarks>
///     Kept apart from the <see cref="SignInPolicy"/>: that policy is replaced as a whole, and registration has
///     Permissions of its own. Whether email delivery is configured, which registration needs, is checked by the
///     services, not here.
/// </remarks>
public sealed class RegistrationPolicy
{
    /// <summary>
    ///     The Id of the only policy.
    /// </summary>
    public static readonly Guid SingletonId = new("00000000-0000-0000-0000-000000000002");

    private RegistrationPolicy()
    {
    }

    /// <summary>
    ///     The fixed Id.
    /// </summary>
    public Guid Id { get; private set; } = SingletonId;

    /// <summary>
    ///     Whether people can create their own account. Defaults to off.
    /// </summary>
    public bool Enabled { get; private set; }

    /// <summary>
    ///     Whether a new account cannot sign in until an administrator approves it. Defaults to off.
    /// </summary>
    public bool RequireApproval { get; private set; }

    /// <summary>
    ///     Date and time of creation in UTC.
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    ///     Date and time of the last change in UTC.
    /// </summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>
    ///     Creates the policy that applies until another one is saved.
    /// </summary>
    /// <returns>The default policy.</returns>
    public static RegistrationPolicy CreateDefault() => new();

    /// <summary>
    ///     Replaces all settings.
    /// </summary>
    /// <param name="enabled">See <see cref="Enabled"/>.</param>
    /// <param name="requireApproval">See <see cref="RequireApproval"/>.</param>
    public void Update(bool enabled, bool requireApproval)
    {
        Enabled = enabled;
        RequireApproval = requireApproval;
    }

    /// <summary>
    ///     Describes the settings for the audit log.
    /// </summary>
    /// <returns>The settings as text.</returns>
    public string Describe()
    {
        return $"Registration {OnOff(Enabled)}, approval by an administrator {OnOff(RequireApproval)}";
    }

    private static string OnOff(bool value) => value ? "on" : "off";
}
