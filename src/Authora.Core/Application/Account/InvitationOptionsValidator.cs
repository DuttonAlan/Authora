// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Account;

/// <summary>
///     Validates the <see cref="InvitationOptions"/> at startup.
/// </summary>
public sealed class InvitationOptionsValidator : IValidateOptions<InvitationOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, InvitationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.LinkLifetime < InvitationOptions.MinLinkLifetime || options.LinkLifetime > InvitationOptions.MaxLinkLifetime
            ? ValidateOptionsResult.Fail(
                $"'{InvitationOptions.SectionName}:{nameof(InvitationOptions.LinkLifetime)}' must be between "
                + $"{InvitationOptions.MinLinkLifetime} and {InvitationOptions.MaxLinkLifetime}. Use the format d.hh:mm:ss, e.g. 7.00:00:00.")
            : ValidateOptionsResult.Success;
    }
}
