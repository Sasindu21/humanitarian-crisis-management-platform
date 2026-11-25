using HumanitarianCrisis.Api.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HumanitarianCrisis.Api.Health;

public sealed class DatabaseHealthCheck(
    ApplicationDbContext db,
    ILogger<DatabaseHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Database readiness check failed. ExceptionType={ExceptionType}",
                exception.GetType().Name);
            return HealthCheckResult.Unhealthy();
        }
    }
}
