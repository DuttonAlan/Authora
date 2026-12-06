// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.Account;

/// <summary>
///     Settings of the invitations by email, bound from the section <see cref="SectionName"/>.
/// </summary>
/// <remarks>
///     Invitations need email delivery (<c>Authora:Email:Host</c>). Without it, administrators set an initial password.
/// </remarks>
public sealed class InvitationOptions
{
    /// <summary>
    ///     The configuration section of the settings.
    /// </summary>
    public const string SectionName = "Authora:Invitations";

    /// <summary>
    ///     Lower limit of <see cref="LinkLifetime"/>.
    /// </summary>
    public static readonly TimeSpan MinLinkLifetime = TimeSpan.FromHours(1);

    /// <summary>
    ///     Upper limit of <see cref="LinkLifetime"/>.
    /// </summary>
    public static readonly TimeSpan MaxLinkLifetime = EmailToken.MaxLifetime;

    /// <summary>
    ///     How long the link of an invitation works. Defaults to 7 days, between <see cref="MinLinkLifetime"/> and
    ///     <see cref="MaxLinkLifetime"/>.
    /// </summary>
    public TimeSpan LinkLifetime { get; set; } = TimeSpan.FromDays(7);
}
