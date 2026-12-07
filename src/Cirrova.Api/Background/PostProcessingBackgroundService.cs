using Cirrova.Core.Collection;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Alerting;
using Microsoft.Extensions.Configuration;

namespace Cirrova.Api.Background;

/// <summary>
/// Consumes <see cref="PostProcessingRequest"/> items enqueued by the collection worker and
/// runs recommendation evaluation, cost anomaly detection, and budget alert checks against the
/// newly collected data. Runs concurrently up to <c>Cirrova:Collection:MaxConcurrentPostProcessingRuns</c>
/// (default 4), independently of the collection worker's own concurrency.
/// </summary>
public sealed class PostProcessingBackgroundService(
    IPostProcessingQueue queue,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IAuditLogger auditLogger,
    IBeaconWebhookService beaconWebhook,
    ILogger<PostProcessingBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Post-processing background service started");

        var timeoutMinutes  = configuration.GetValue("Cirrova:Collection:PostProcessingTimeoutMinutes", 30);
        var maxConcurrent   = configuration.GetValue("Cirrova:Collection:MaxConcurrentPostProcessingRuns", 4);
        var runTimeout      = TimeSpan.FromMinutes(Math.Max(1, timeoutMinutes));

        try
        {
            await Parallel.ForEachAsync(
                queue.ReadAllAsync(stoppingToken),
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Max(1, maxConcurrent),
                    CancellationToken      = stoppingToken
                },
                async (request, ct) =>
                {
                    logger.LogInformation(
                        "Post-processing started for run {RunId} ({SubscriptionCount} subscription(s))",
                        request.RunId, request.SubscriptionIds.Count);

                    auditLogger.SnapshotRunProcessingStarted(
                        request.RunId, request.SubscriptionIds.Count, request.OrganisationId);

                    using var perRunCts = new CancellationTokenSource(runTimeout);
                    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, perRunCts.Token);

                    try
                    {
                        await using var scope = scopeFactory.CreateAsyncScope();
                        await ProcessAsync(request, scope, linkedCts.Token);

                        auditLogger.SnapshotRunProcessingCompleted(
                            request.RunId,
                            request.SubscriptionIds.Count,
                            request.ResourcesCollected,
                            request.CostRowsCollected,
                            request.UtilisationRowsCollected,
                            request.OrganisationId);

                        logger.LogInformation("Post-processing completed for run {RunId}", request.RunId);
                    }
                    catch (OperationCanceledException) when (perRunCts.IsCancellationRequested && !ct.IsCancellationRequested)
                    {
                        logger.LogError(
                            "Post-processing for run {RunId} exceeded the {Timeout}-minute timeout and was cancelled",
                            request.RunId, timeoutMinutes);
                        await MarkPostProcessingFailedAsync(
                            request, $"Post-processing exceeded the {timeoutMinutes}-minute timeout and was cancelled.", ct);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogError(ex, "Post-processing for run {RunId} failed", request.RunId);
                        auditLogger.SnapshotRunProcessingFailed(request.RunId, ex.Message, request.OrganisationId);
                        await MarkPostProcessingFailedAsync(request, ex.Message, ct);
                    }
                });
        }
        catch (OperationCanceledException) { }

        logger.LogInformation("Post-processing background service stopped");
    }

    private async Task ProcessAsync(
        PostProcessingRequest request, IServiceScope scope, CancellationToken ct)
    {
        var recommendationEvaluator = scope.ServiceProvider.GetRequiredService<IRecommendationEvaluator>();
        var costAnomalyDetector     = scope.ServiceProvider.GetRequiredService<ICostAnomalyDetector>();
        var budgetAlertService      = scope.ServiceProvider.GetRequiredService<IBudgetAlertService>();
        var runRepo                 = scope.ServiceProvider.GetRequiredService<ISnapshotRunRepository>();

        if (request.SubscriptionIds.Count > 0)
        {
            // Each step is non-fatal: a failure here should not prevent the run from
            // being marked Completed or block subsequent post-processing jobs.
            try { await recommendationEvaluator.EvaluateAsync(request.SubscriptionIds, request.OrganisationId, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { logger.LogWarning(ex, "Run {RunId}: recommendation evaluation failed (non-fatal)", request.RunId); }

            try { await costAnomalyDetector.DetectAsync(request.SubscriptionIds, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { logger.LogWarning(ex, "Run {RunId}: cost anomaly detection failed (non-fatal)", request.RunId); }

            try { await budgetAlertService.CheckAndSendAlertsAsync(request.SubscriptionIds, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { logger.LogWarning(ex, "Run {RunId}: budget alert checks failed (non-fatal)", request.RunId); }
        }

        var run = await runRepo.GetByIdInternalAsync(request.RunId, ct);
        if (run is not null)
        {
            run.Status      = RunStatus.Completed;
            run.CompletedAt = DateTime.UtcNow;
            await runRepo.UpdateAsync(run, ct);

            if (request.OrganisationId.HasValue)
            {
                var completedCount = await runRepo.CountCompletedForOrganisationAsync(request.OrganisationId.Value, ct);
                if (completedCount == 1)
                    _ = beaconWebhook.SendFirstIngestionCompletedAsync(request.OrganisationId.Value, CancellationToken.None);
            }
        }
    }

    private async Task MarkPostProcessingFailedAsync(
        PostProcessingRequest request, string error, CancellationToken ct)
    {
        try
        {
            await using var scope  = scopeFactory.CreateAsyncScope();
            var runRepo            = scope.ServiceProvider.GetRequiredService<ISnapshotRunRepository>();
            var webhookService     = scope.ServiceProvider.GetRequiredService<IWebhookService>();
            var run                = await runRepo.GetByIdInternalAsync(request.RunId, ct);
            if (run is { Status: RunStatus.Processing })
            {
                run.Status       = RunStatus.Failed;
                run.CompletedAt  = DateTime.UtcNow;
                run.ErrorMessage = error;
                await runRepo.UpdateAsync(run, ct);
                auditLogger.SnapshotRunProcessingFailed(request.RunId, error, request.OrganisationId);

                if (run.TenancyId.HasValue)
                {
                    try
                    {
                        var payload = new
                        {
                            eventType  = "snapshotFailed",
                            eventId    = Guid.NewGuid().ToString(),
                            occurredAt = DateTime.UtcNow.ToString("o"),
                            tenancyId  = run.TenancyId.Value.ToString(),
                            data       = new { runId = request.RunId.ToString(), errorMessage = error },
                        };
                        await webhookService.DispatchAsync(
                            run.TenancyId.Value,
                            WebhookEventType.SnapshotFailed,
                            payload,
                            request.OrganisationId,
                            ct);
                    }
                    catch (Exception webhookEx) when (webhookEx is not OperationCanceledException)
                    {
                        logger.LogWarning(webhookEx, "Failed to dispatch SnapshotFailed webhook for run {RunId}", request.RunId);
                    }

                    if (request.OrganisationId.HasValue)
                    {
                        try
                        {
                            var alertDispatcher = scope.ServiceProvider.GetRequiredService<IAlertDispatcher>();
                            await alertDispatcher.DispatchAsync(new AlertEvent
                            {
                                OrganisationId = request.OrganisationId.Value,
                                EventType      = AlertEventType.SnapshotFailed,
                                EntityId       = request.RunId.ToString(),
                                EntityStateKey = "failed",
                                TenancyId      = run.TenancyId,
                                Payload        = new
                                {
                                    runId        = request.RunId,
                                    tenancyId    = run.TenancyId,
                                    errorMessage = error,
                                    failedAt     = DateTime.UtcNow,
                                },
                            }, ct);
                        }
                        catch (Exception alertEx) when (alertEx is not OperationCanceledException)
                        {
                            logger.LogWarning(alertEx, "Failed to dispatch SnapshotFailed alert for run {RunId}", request.RunId);
                        }
                    }
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to persist failed status for post-processing run {RunId}", request.RunId);
        }
    }
}
