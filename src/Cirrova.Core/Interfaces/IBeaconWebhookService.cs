namespace Cirrova.Core.Interfaces;

public sealed record BeaconImportContact(string? Email, string? FirstName, string? LastName);

public interface IBeaconWebhookService
{
    Task SendOrganisationSignedUpAsync(Guid organisationId, string organisationName, string? source, string? country, string? plan, CancellationToken ct = default);
    Task SendOwnerAssignedAsync(Guid organisationId, string? firstName, string? lastName, string? email, CancellationToken ct = default);
    Task SendAzureTenantConnectedAsync(Guid organisationId, string? azureTenantId, int? subscriptionCount, CancellationToken ct = default);
    Task SendAzureTenantDisconnectedAsync(Guid organisationId, CancellationToken ct = default);
    Task SendFirstIngestionCompletedAsync(Guid organisationId, CancellationToken ct = default);
    Task SendTrialStartedAsync(Guid organisationId, DateTime occurredAt, DateTime? trialEndDate, CancellationToken ct = default);
    Task SendTrialExpiredAsync(Guid organisationId, CancellationToken ct = default);
    Task SendBillingSucceededAsync(Guid organisationId, CancellationToken ct = default);
    Task SendSubscriptionChangedAsync(Guid organisationId, string? licenceType, CancellationToken ct = default);
    Task SendUserAddedAsync(Guid organisationId, string? email, string? firstName, string? lastName, CancellationToken ct = default);
    Task SendUserRemovedAsync(Guid organisationId, string email, CancellationToken ct = default);
    Task SendAdminLoginAsync(Guid organisationId, string? email, CancellationToken ct = default);
    Task SendTrialNudgeEmailAsync(Guid organisationId, int trialDay, IReadOnlyList<(string? Name, string Email)> owners, CancellationToken ct = default);
    Task<string?> SendSupportCaseAsync(Guid organisationId, string subject, string? description, string? type, string? priority, string? correlationId, string? userId, string? userEmail, string? userName, CancellationToken ct = default);
    Task SendOrganisationImportAsync(
        Guid organisationId, string organisationName,
        string? status, string? plan, string? billingStatus,
        bool azureTenantConnected, string? azureTenantId, string? azureTenantDisplayName,
        DateTime? lastAdminLogon,
        DateTime? lastIngestionAt, string? lastIngestionStatus, bool lastIngestionCompleted,
        BeaconImportContact? owner, IReadOnlyList<BeaconImportContact> users,
        CancellationToken ct = default);
}
