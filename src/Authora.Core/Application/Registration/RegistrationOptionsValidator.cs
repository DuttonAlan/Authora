// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Registration;

/// <summary>
///     Validates the <see cref="RegistrationOptions"/> at startup.
/// </summary>
public sealed class RegistrationOptionsValidator : IValidateOptions<RegistrationOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, RegistrationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        var section = RegistrationOptions.SectionName;

        if (options.LinkLifetime < RegistrationOptions.MinLinkLifetime || options.LinkLifetime > RegistrationOptions.MaxLinkLifetime)
        {
            failures.Add(
                $"'{section}:{nameof(RegistrationOptions.LinkLifetime)}' must be between "
                + $"{RegistrationOptions.MinLinkLifetime} and {RegistrationOptions.MaxLinkLifetime}. Use the format "
                + "d.hh:mm:ss, e.g. 1.00:00:00 or 02:00:00; a plain number is read as days.");
        }

        if (options.MaxEmailsPerHour is < 1 or > RegistrationOptions.MaxEmailsPerHourLimit)
        {
            failures.Add(
                $"'{section}:{nameof(RegistrationOptions.MaxEmailsPerHour)}' must be between 1 and {RegistrationOptions.MaxEmailsPerHourLimit}.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}
