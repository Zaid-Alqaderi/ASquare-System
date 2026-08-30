using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

/// <summary>
/// Reports reconciliation-partition admission independently of public submission readiness.
/// Acceptance saturation must not appear here, and reconciliation saturation must not fail
/// public settings/routes.
/// </summary>
internal sealed class QuarantineReconciliationHealthCheck : IHealthCheck
{
    private readonly ISubmissionCleanupSupervisor _supervisor;

    public QuarantineReconciliationHealthCheck(ISubmissionCleanupSupervisor supervisor)
    {
        _supervisor = supervisor;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_supervisor.IsAcceptingReservations)
        {
            return Task.FromResult(
                HealthCheckResult.Unhealthy("Reconciliation supervisor is not accepting reservations."));
        }

        if (_supervisor.IsReconciliationSaturated)
        {
            return Task.FromResult(
                HealthCheckResult.Unhealthy("Reconciliation capacity is saturated."));
        }

        return Task.FromResult(HealthCheckResult.Healthy());
    }
}
