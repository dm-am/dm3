using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DM.Web.API.HostedServices;

/// <summary>
/// Whether the warmup of this instance has ended, and the readiness check that answers with it.
/// </summary>
/// <remarks>
/// Ended, not succeeded: a failed or overlong warmup leaves the instance slower, not wrong.
/// </remarks>
internal sealed class WarmupState : IHealthCheck
{
    private volatile bool _ended;

    /// <summary>Records that the warmup is over, whatever its result.</summary>
    internal void MarkEnded() => _ended = true;

    /// <inheritdoc />
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(_ended
            ? HealthCheckResult.Healthy("The warmup has ended.")
            : HealthCheckResult.Unhealthy("The warmup has not ended yet."));
}
