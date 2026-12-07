using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Background;

/// <summary>
/// Polls every 30 seconds for webhook deliveries that are due for a retry and
/// re-attempts them. Retry schedule: 60s, 5m, 15m, 30m, 60m, 120m (max 7 attempts total).
/// Deliveries that exceed all retries are marked as permanently failed.
/// </summary>
public sealed class WebhookRetryBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<WebhookRetryBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Webhook retry background service started");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var webhookService = scope.ServiceProvider.GetRequiredService<IWebhookService>();
                    await webhookService.RetryPendingDeliveriesAsync(stoppingToken);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Webhook retry cycle failed (non-fatal)");
                }
            }
        }
        catch (OperationCanceledException) { }

        logger.LogInformation("Webhook retry background service stopped");
    }
}
