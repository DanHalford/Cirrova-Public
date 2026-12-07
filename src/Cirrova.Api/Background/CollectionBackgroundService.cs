using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Cirrova.Api.Background;

public sealed class CollectionBackgroundService(
    ICollectionQueue queue,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<CollectionBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Collection background service started");

        await MarkOrphanedRunsAsync(stoppingToken);

        var timeoutMinutes    = configuration.GetValue("Cirrova:Collection:RunTimeoutMinutes", 60);
        var maxConcurrentRuns = configuration.GetValue("Cirrova:Collection:MaxConcurrentRuns", 2);
        var runTimeout        = TimeSpan.FromMinutes(Math.Max(1, timeoutMinutes));

        try
        {
            await Parallel.ForEachAsync(
                queue.ReadAllAsync(stoppingToken),
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Max(1, maxConcurrentRuns),
                    CancellationToken      = stoppingToken
                },
                async (request, ct) =>
                {
                    if (request.ScheduledAfter is { } after)
                    {
                        var delay = after - DateTime.UtcNow;
                        if (delay > TimeSpan.Zero)
                        {
                            logger.LogInformation(
                                "Collection run {RunId} is scheduled to start in {Seconds:F0}s — waiting",
                                request.RunId, delay.TotalSeconds);
                            await Task.Delay(delay, ct);
                        }
                    }

                    logger.LogInformation("Processing collection run {RunId}", request.RunId);

                    using var perRunCts = new CancellationTokenSource(runTimeout);
                    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, perRunCts.Token);

                    try
                    {
                        await using var scope   = scopeFactory.CreateAsyncScope();
                        var service             = scope.ServiceProvider.GetRequiredService<ICollectionService>();
                        await service.ExecuteAsync(request, linkedCts.Token);
                        logger.LogInformation("Collection run {RunId} completed successfully", request.RunId);
                    }
                    catch (OperationCanceledException) when (perRunCts.IsCancellationRequested && !ct.IsCancellationRequested)
                    {
                        logger.LogError(
                            "Collection run {RunId} exceeded the {Timeout}-minute timeout and was cancelled",
                            request.RunId, timeoutMinutes);
                        await MarkRunTimedOutAsync(request.RunId, timeoutMinutes, ct);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogError(ex, "Collection run {RunId} failed", request.RunId);
                    }
                });
        }
        catch (OperationCanceledException) { }

        logger.LogInformation("Collection background service stopped");
    }

    private async Task MarkOrphanedRunsAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var runRepo           = scope.ServiceProvider.GetRequiredService<ISnapshotRunRepository>();
            var count             = await runRepo.MarkOrphanedRunsAsync(ct);
            if (count > 0)
                logger.LogWarning(
                    "Marked {Count} orphaned collection run(s) as Failed — they were still in-flight when the process last exited",
                    count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error recovering orphaned collection runs on startup");
        }
    }

    private async Task MarkRunTimedOutAsync(Guid runId, int timeoutMinutes, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var runRepo           = scope.ServiceProvider.GetRequiredService<ISnapshotRunRepository>();
            var run               = await runRepo.GetByIdInternalAsync(runId, ct);
            if (run is { Status: RunStatus.Running })
            {
                run.Status       = RunStatus.Failed;
                run.CompletedAt  = DateTime.UtcNow;
                run.ErrorMessage = $"Run exceeded the {timeoutMinutes}-minute timeout and was cancelled.";
                await runRepo.UpdateAsync(run, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to persist timed-out status for run {RunId}", runId);
        }
    }
}
