// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     Validates the <see cref="WebhookOptions"/> at startup.
/// </summary>
public sealed class WebhookOptionsValidator : IValidateOptions<WebhookOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, WebhookOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        var section = WebhookOptions.SectionName;

        if (options.Timeout < WebhookOptions.MinTimeout || options.Timeout > WebhookOptions.MaxTimeout)
        {
            failures.Add($"'{section}:{nameof(WebhookOptions.Timeout)}' must be between {WebhookOptions.MinTimeout} and {WebhookOptions.MaxTimeout}.");
        }

        if (options.MaxAttempts is < 1 or > WebhookOptions.MaxMaxAttempts)
        {
            failures.Add($"'{section}:{nameof(WebhookOptions.MaxAttempts)}' must be between 1 and {WebhookOptions.MaxMaxAttempts}.");
        }

        if (options.MaxAge < WebhookOptions.MinMaxAge || options.MaxAge > WebhookOptions.MaxMaxAge)
        {
            failures.Add($"'{section}:{nameof(WebhookOptions.MaxAge)}' must be between {WebhookOptions.MinMaxAge} and {WebhookOptions.MaxMaxAge}.");
        }

        if (options.PollInterval < WebhookOptions.MinPollInterval || options.PollInterval > WebhookOptions.MaxPollInterval)
        {
            failures.Add($"'{section}:{nameof(WebhookOptions.PollInterval)}' must be between {WebhookOptions.MinPollInterval} and {WebhookOptions.MaxPollInterval}.");
        }

        if (options.BatchSize is < 1 or > WebhookOptions.MaxBatchSize)
        {
            failures.Add($"'{section}:{nameof(WebhookOptions.BatchSize)}' must be between 1 and {WebhookOptions.MaxBatchSize}.");
        }

        if (options.MaxConsecutiveFailures is < 1 or > WebhookOptions.MaxMaxConsecutiveFailures)
        {
            failures.Add(
                $"'{section}:{nameof(WebhookOptions.MaxConsecutiveFailures)}' must be between 1 and {WebhookOptions.MaxMaxConsecutiveFailures}.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}
