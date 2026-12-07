using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Background;

/// <summary>
/// Processes queued report run IDs, executing each run end-to-end via
/// <see cref="IReportService"/>. Mirrors the pattern used by
/// <see cref="CollectionBackgroundService"/>.
/// </summary>
public sealed class ReportBackgroundService(
    IReportQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ReportBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Report background service started");

        try
        {
            await foreach (var reportRunId in queue.ReadAllAsync(stoppingToken))
            {
                logger.LogInformation("Processing report run {RunId}", reportRunId);
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<IReportService>();
                    await service.ExecuteAsync(reportRunId, stoppingToken);
                    logger.LogInformation("Report run {RunId} completed successfully", reportRunId);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // ReportExecutionService is responsible for persisting the failure status;
                    // we log here and continue processing the next queued run.
                    logger.LogError(ex, "Report run {RunId} failed", reportRunId);
                }
            }
        }
        catch (OperationCanceledException) { }

        logger.LogInformation("Report background service stopped");
    }
}
