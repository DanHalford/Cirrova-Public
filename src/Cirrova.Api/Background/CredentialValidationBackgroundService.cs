using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Auth;
using Cirrova.Infrastructure.Email;
using Microsoft.AspNetCore.DataProtection;

namespace Cirrova.Api.Background;

/// <summary>
/// Runs every 6 hours, tests Azure credentials for all enabled tenancies, updates their
/// health state, and emails org owners and tenancy admins when credentials start failing.
/// </summary>
public sealed class CredentialValidationBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<CredentialValidationBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval       = TimeSpan.FromHours(6);
    private static readonly TimeSpan NotifyCooldown = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Credential validation service started");

        using var timer = new PeriodicTimer(Interval);
        do
        {
            await RunValidationPassAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));

        logger.LogInformation("Credential validation service stopped");
    }

    private async Task RunValidationPassAsync(CancellationToken ct)
    {
        try
        {
            await using var scope      = scopeFactory.CreateAsyncScope();
            var tenancyRepo            = scope.ServiceProvider.GetRequiredService<ITenancyRepository>();
            var orgRepo                = scope.ServiceProvider.GetRequiredService<IOrganisationRepository>();
            var tester                 = scope.ServiceProvider.GetRequiredService<ITenancyCredentialTestService>();
            var dataProtection         = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
            var emailService           = scope.ServiceProvider.GetService<IEmailService>();
            var platformSettingsRepo   = scope.ServiceProvider.GetRequiredService<IPlatformSettingsRepository>();
            var configuration          = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var userRepo               = scope.ServiceProvider.GetRequiredService<IUserRepository>();

            var tenancies = await tenancyRepo.GetAllEnabledAsync(ct);
            if (tenancies.Count == 0) return;

            var settings = await platformSettingsRepo.GetAsync(ct);
            var appUrl   = configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty;
            var protector = dataProtection.CreateProtector(CredentialResolver.ProtectorPurpose);

            logger.LogInformation("Credential validation: checking {Count} tenancies", tenancies.Count);

            foreach (var tenancy in tenancies)
            {
                if (ct.IsCancellationRequested) break;

                var cred = tenancy.Credentials.FirstOrDefault(c => c.IsActive);
                if (cred is null)
                {
                    logger.LogWarning("Tenancy {TenancyId} ({Name}) has no active credential; skipping", tenancy.Id, tenancy.Name);
                    continue;
                }

                // Certificates cannot be tested programmatically.
                if (cred.CredentialType == CredentialType.ServicePrincipalCertificate)
                    continue;

                string? clientSecret = null;

                if (cred.CredentialType == CredentialType.ServicePrincipalSecret)
                {
                    if (string.IsNullOrWhiteSpace(cred.EncryptedSecret))
                    {
                        await MarkInvalidAsync(tenancyRepo, tenancy, "No client secret is stored for this credential.", ct);
                        continue;
                    }

                    try
                    {
                        clientSecret = protector.Unprotect(cred.EncryptedSecret);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to decrypt credential for tenancy {TenancyId}", tenancy.Id);
                        await MarkInvalidAsync(tenancyRepo, tenancy, "Credential decryption failed — the stored secret may be corrupted.", ct);
                        continue;
                    }
                }

                TenancyCredentialTestResult result;
                try
                {
                    result = await tester.TestAsync(
                        tenancy.AzureTenantId,
                        cred.CredentialType,
                        cred.ClientId,
                        clientSecret,
                        cred.CertificateThumbprint,
                        ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    result = new TenancyCredentialTestResult(false, 0, ex.Message);
                }

                var now = DateTime.UtcNow;

                if (result.Success)
                {
                    if (tenancy.CredentialStatus != CredentialStatus.Valid)
                        logger.LogInformation("Tenancy {TenancyId} ({Name}) credentials are now valid", tenancy.Id, tenancy.Name);

                    await tenancyRepo.UpdateCredentialStatusAsync(tenancy.Id, CredentialStatus.Valid, now, null, cancellationToken: ct);
                }
                else
                {
                    logger.LogWarning(
                        "Tenancy {TenancyId} ({Name}) credential check failed: {Error}",
                        tenancy.Id, tenancy.Name, result.Error);

                    var wasValid = tenancy.CredentialStatus != CredentialStatus.Invalid;
                    var needsNotify = wasValid
                        || tenancy.CredentialFailureNotifiedAt is null
                        || (now - tenancy.CredentialFailureNotifiedAt.Value) >= NotifyCooldown;

                    DateTime? notifiedAt = tenancy.CredentialFailureNotifiedAt;

                    if (needsNotify && emailService is not null && !string.IsNullOrWhiteSpace(settings.EmailSenderAddress))
                    {
                        var recipients = await GetRecipientsAsync(orgRepo, userRepo, tenancy.OrganisationId, tenancy.Id, ct);

                        foreach (var (email, name) in recipients)
                        {
                            try
                            {
                                var htmlBody = EmailTemplateRenderer.Render("credential-failed.html", new Dictionary<string, string>
                                {
                                    ["RecipientName"] = name,
                                    ["TenancyName"]   = tenancy.Name,
                                    ["ErrorDetail"]   = result.Error ?? "Unknown error",
                                    ["SettingsUrl"]   = $"{appUrl}/org-settings/tenancies/{tenancy.Id}",
                                    ["AppUrl"]        = appUrl,
                                });

                                await emailService.SendAsync(
                                    fromAddress:       settings.EmailSenderAddress,
                                    fromDisplayName:   settings.EmailSenderDisplayName ?? settings.EmailSenderAddress,
                                    toAddress:         email,
                                    toDisplayName:     name,
                                    subject:           $"Azure credential failure — {tenancy.Name}",
                                    htmlBody:          htmlBody,
                                    cancellationToken: ct);
                            }
                            catch (Exception ex) when (ex is not OperationCanceledException)
                            {
                                logger.LogError(ex,
                                    "Failed to send credential failure email to {Email} for tenancy {TenancyId}",
                                    email, tenancy.Id);
                            }
                        }

                        notifiedAt = now;
                    }

                    await tenancyRepo.UpdateCredentialStatusAsync(tenancy.Id, CredentialStatus.Invalid, now, result.Error, notifiedAt, ct);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Credential validation pass failed");
        }
    }

    private static async Task MarkInvalidAsync(
        ITenancyRepository repo,
        Core.Models.AzureTenancy tenancy,
        string error,
        CancellationToken ct)
    {
        await repo.UpdateCredentialStatusAsync(
            tenancy.Id, CredentialStatus.Invalid, DateTime.UtcNow, error,
            tenancy.CredentialFailureNotifiedAt, ct);
    }

    private static async Task<List<(string Email, string Name)>> GetRecipientsAsync(
        IOrganisationRepository orgRepo,
        IUserRepository userRepo,
        Guid orgId,
        Guid tenancyId,
        CancellationToken ct)
    {
        var seen    = new HashSet<Guid>();
        var results = new List<(string, string)>();

        var orgMembers = await orgRepo.GetMembersAsync(orgId, ct);
        foreach (var m in orgMembers.Where(m => m.IsOwner))
        {
            if (!seen.Add(m.UserId)) continue;
            var user = await userRepo.GetByIdAsync(m.UserId, ct);
            if (user is not null) results.Add((user.Email, user.DisplayName));
        }

        var tenancyMembers = await orgRepo.GetTenancyMembersAsync(tenancyId, ct);
        foreach (var m in tenancyMembers.Where(m => m.Role == TenancyRole.Admin))
        {
            if (!seen.Add(m.UserId)) continue;
            var user = await userRepo.GetByIdAsync(m.UserId, ct);
            if (user is not null) results.Add((user.Email, user.DisplayName));
        }

        return results;
    }
}
