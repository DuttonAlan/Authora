// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.Registration;

/// <summary>
///     Settings of self-registration, bound from the section <see cref="SectionName"/>. Whether it is on is decided in
///     the admin interface, see <see cref="RegistrationPolicy"/>.
/// </summary>
/// <remarks>
///     Registration needs email delivery (<c>Authora:Email:Host</c>): the account is only created once the person opened
///     the link sent to their address.
/// </remarks>
public sealed class RegistrationOptions
{
    /// <summary>
    ///     The configuration section of the settings.
    /// </summary>
    public const string SectionName = "Authora:Registration";

    /// <summary>
    ///     Lower limit of <see cref="LinkLifetime"/>.
    /// </summary>
    public static readonly TimeSpan MinLinkLifetime = TimeSpan.FromMinutes(15);

    /// <summary>
    ///     Upper limit of <see cref="LinkLifetime"/>.
    /// </summary>
    public static readonly TimeSpan MaxLinkLifetime = PendingRegistration.MaxLifetime;

    /// <summary>
    ///     Upper limit of <see cref="MaxEmailsPerHour"/>.
    /// </summary>
    public const int MaxEmailsPerHourLimit = 100;

    /// <summary>
    ///     How long the link to confirm a registration works. Defaults to 24 hours, between <see cref="MinLinkLifetime"/>
    ///     and <see cref="MaxLinkLifetime"/>.
    /// </summary>
    public TimeSpan LinkLifetime { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    ///     How many registration emails (links and notices that an account exists) an address gets per hour, against
    ///     flooding a mailbox. Defaults to 3, between 1 and <see cref="MaxEmailsPerHourLimit"/>.
    /// </summary>
    public int MaxEmailsPerHour { get; set; } = 3;
}
