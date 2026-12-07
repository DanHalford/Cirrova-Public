using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Background;

/// <summary>
/// Runs once daily at 09:00 UTC and sends a trial conversion nudge email for each active trial
/// organisation, based on how many days have elapsed since the trial started.
/// Emails are sent for days 1–15. Sending stops as soon as SaasIsTrial is cleared (conversion).
/// </summary>
public sealed class TrialNudgeBackgroundService(
    IServiceScopeFactory scopeFactory,
    IBeaconWebhookService beacon,
    ILogger<TrialNudgeBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Trial nudge email service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = GetDelayUntilNextRun();

            logger.LogInformation(
                "Next trial nudge pass in {Delay:hh\\:mm\\:ss} at {ScheduledAt:u}",
                delay,
                DateTime.UtcNow.Add(delay));

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await RunNudgePassAsync(stoppingToken);
        }

        logger.LogInformation("Trial nudge email service stopped");
    }

    private async Task RunNudgePassAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var orgRepo  = scope.ServiceProvider.GetRequiredService<IOrganisationRepository>();
            var userRepo = scope.ServiceProvider.GetRequiredService<IUserRepository>();

            var orgs  = await orgRepo.GetAllAsync(ct);
            var today = DateTime.UtcNow.Date;

            foreach (var org in orgs)
            {
                if (ct.IsCancellationRequested) break;

                if (!org.SaasIsTrial || org.SaasTrialStartedAt is null)
                    continue;

                var trialDay = (today - org.SaasTrialStartedAt.Value.Date).Days;
                if (trialDay < 1 || trialDay > 15)
                    continue;

                try
                {
                    var members = await orgRepo.GetMembersAsync(org.Id, ct);
                    var owners  = new List<(string? Name, string Email)>();

                    foreach (var membership in members.Where(m => m.IsOwner))
                    {
                        var user = await userRepo.GetByIdAsync(membership.UserId, ct);
                        if (user is not null)
                            owners.Add((user.DisplayName, user.Email));
                    }

                    if (owners.Count == 0)
                    {
                        logger.LogWarning(
                            "Trial nudge skipped for org {OrgId} ({OrgName}) — no owners found",
                            org.Id, org.Name);
                        continue;
                    }

                    await beacon.SendTrialNudgeEmailAsync(org.Id, trialDay, owners, ct);

                    logger.LogInformation(
                        "Trial nudge webhook sent for org {OrgId} ({OrgName}), trial day {TrialDay}",
                        org.Id, org.Name, trialDay);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex,
                        "Trial nudge webhook failed for org {OrgId} ({OrgName})",
                        org.Id, org.Name);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Trial nudge pass failed");
        }
    }

    /// <summary>Returns the delay until 09:00 UTC today, or tomorrow if that has already passed.</summary>
    private static TimeSpan GetDelayUntilNextRun()
    {
        var now  = DateTime.UtcNow;
        var next = now.Date.AddHours(9);
        if (next <= now)
            next = next.AddDays(1);
        return next - now;
    }
}
