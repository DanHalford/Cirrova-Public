using Cirrova.Infrastructure.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Cirrova.Api.Health;

/// <summary>Readiness check: the PostgreSQL database accepts connections.</summary>
public sealed class DatabaseHealthCheck(CirrovaDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Database is unreachable.");
        }
        catch (Exception ex)
        {
            // The probe response carries only the overall status; the detail goes to the log.
            return HealthCheckResult.Unhealthy("Database check failed.", ex);
        }
    }
}
