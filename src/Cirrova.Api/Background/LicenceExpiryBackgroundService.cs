using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Background;

/// <summary>
/// Daily background service that detects expired trials and fires Beacon lifecycle events.
/// Also provides the hook point for future trial-expiry warning emails.
/// </summary>
public sealed class LicenceExpiryBackgroundService(
    IServiceScopeFactory scopeFactory,
    IBeaconWebhookService beaconWebhook,
    ILogger<LicenceExpiryBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Licence expiry background service started");

        // Run immediately on startup to catch any expirations missed while the service was down,
        // then repeat every 24 hours.
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            await RunCheckAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));

        logger.LogInformation("Licence expiry background service stopped");
    }

    private async Task RunCheckAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var orgRepo = scope.ServiceProvider.GetRequiredService<IOrganisationRepository>();

            var now  = DateTime.UtcNow;
            var orgs = await orgRepo.GetAllAsync(ct);

            var expiredTrials = orgs
                .Where(o => o.SaasIsTrial && o.SaasLicenceExpiresAt.HasValue && o.SaasLicenceExpiresAt.Value <= now)
                .ToList();

            if (expiredTrials.Count == 0)
            {
                logger.LogDebug("Licence expiry check: no expired trials found");
                return;
            }

            logger.LogInformation("Licence expiry check: {Count} expired trial(s) found", expiredTrials.Count);

            foreach (var org in expiredTrials)
            {
                try
                {
                    // Clear the trial flag first so a service restart doesn't refire the event.
                    org.SaasIsTrial = false;
                    await orgRepo.UpdateAsync(org, ct);

                    _ = beaconWebhook.SendTrialExpiredAsync(org.Id, CancellationToken.None);

                    logger.LogInformation(
                        "Trial expired: organisation {OrgId} ({OrgName}), expired at {ExpiryDate}",
                        org.Id, org.Name, org.SaasLicenceExpiresAt);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Failed to process trial expiry for organisation {OrgId}", org.Id);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Licence expiry check failed");
        }
    }
}
