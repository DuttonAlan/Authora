// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Options;

namespace Authora.Api.Telemetry;

/// <summary>
///     Validates the <see cref="TelemetryOptions"/> at startup.
/// </summary>
public sealed class TelemetryOptionsValidator : IValidateOptions<TelemetryOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, TelemetryOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Also rejects NaN, which fails both comparisons.
        if (!(options.TraceSampleRatio >= 0 && options.TraceSampleRatio <= 1))
        {
            return ValidateOptionsResult.Fail(
                $"'{TelemetryOptions.SectionName}:{nameof(TelemetryOptions.TraceSampleRatio)}' must be between 0 and 1.");
        }

        return ValidateOptionsResult.Success;
    }
}
