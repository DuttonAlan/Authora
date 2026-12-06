// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Authora.Infrastructure.HealthChecks;

/// <summary>
///     Reports <see cref="HealthStatus.Unhealthy"/> as soon as the instance begins to shut down, so a load balancer that
///     polls the readiness check stops sending it requests while it completes those in progress.
/// </summary>
/// <param name="lifetime">The lifetime of the host, which signals the shutdown.</param>
public sealed class ShutdownHealthCheck(IHostApplicationLifetime lifetime) : IHealthCheck
{
    /// <inheritdoc/>
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(lifetime.ApplicationStopping.IsCancellationRequested
            ? HealthCheckResult.Unhealthy("The instance is shutting down.")
            : HealthCheckResult.Healthy("The instance is running."));
    }
}
