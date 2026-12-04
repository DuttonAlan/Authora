// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.OAuth.Dpop;

/// <summary>
///     Validates the <see cref="DpopOptions"/> at startup.
/// </summary>
public sealed class DpopOptionsValidator : IValidateOptions<DpopOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, DpopOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // iat is sent in whole seconds.
        if (options.ProofLifetime < TimeSpan.FromSeconds(1) || options.ProofLifetime > DpopOptions.MaxProofLifetime)
        {
            return ValidateOptionsResult.Fail(
                $"'{DpopOptions.SectionName}:{nameof(DpopOptions.ProofLifetime)}' must be at least 1 second "
                + $"and at most {DpopOptions.MaxProofLifetime}.");
        }

        return ValidateOptionsResult.Success;
    }
}
