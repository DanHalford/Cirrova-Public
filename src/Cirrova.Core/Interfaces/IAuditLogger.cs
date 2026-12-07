namespace Cirrova.Core.Interfaces;

/// <summary>
/// Writes structured audit events for security-relevant and user-initiated actions.
/// All events are enriched with OrganisationId and UserId context where available so
/// that org owners can query their own activity log via the portal.
/// IP address and user agent are captured automatically from the ambient HTTP request.
/// </summary>
public interface IAuditLogger
{
    // ── Auth ──────────────────────────────────────────────────────────────────
    void UserLoggedIn(Guid userId, string email, Guid organisationId, string method);
    void UserLoginFailed(string email, string reason);

    // ── API keys ──────────────────────────────────────────────────────────────
    void ApiKeyCreated(Guid apiKeyId, string keyPrefix, string name, Guid organisationId, Guid createdByUserId);
    void ApiKeyRevoked(Guid apiKeyId, string keyPrefix, string name, Guid organisationId, Guid revokedByUserId);
    void ApiKeyUsed(Guid apiKeyId, string keyPrefix, Guid organisationId, string path);
    void ApiKeyAuthFailed(string? keyPrefix, string reason, string path);

    // ── Organisations ─────────────────────────────────────────────────────────
    void OrganisationCreated(Guid organisationId, string name, Guid createdByUserId);
    void OrganisationRenamed(Guid organisationId, string oldName, string newName, Guid renamedByUserId);
    void OrganisationDeleted(Guid organisationId, string name, Guid deletedByUserId);
    void OrganisationSsoConfigChanged(Guid organisationId, string action, Guid changedByUserId);
    void OrganisationLogoChanged(Guid organisationId, string action, Guid changedByUserId);
    void OrganisationMfaEnforcementChanged(Guid organisationId, bool enforced, Guid changedByUserId);

    // ── Users / invitations ───────────────────────────────────────────────────
    void UserInvited(Guid organisationId, string inviteeEmail, Guid invitedByUserId, bool isNewUser);
    void InviteEmailSent(Guid organisationId, string inviteeEmail, bool success, string? error = null);
    void UserRoleChanged(Guid organisationId, Guid targetUserId, bool isOwner, Guid changedByUserId);
    void UserTenancyRoleChanged(Guid organisationId, Guid tenancyId, Guid targetUserId, string newRole, Guid changedByUserId);
    void UserTenancyAccessRevoked(Guid organisationId, Guid tenancyId, Guid targetUserId, Guid revokedByUserId);
    void UserDeleted(Guid organisationId, Guid deletedUserId, string email, Guid deletedByUserId);

    // ── MFA ───────────────────────────────────────────────────────────────────
    void MfaEnrolled(Guid userId, Guid organisationId);
    void MfaRemoved(Guid userId, Guid organisationId);
    void PasskeyRegistered(Guid userId, Guid organisationId, Guid passkeyId, string name);
    void PasskeyRemoved(Guid userId, Guid organisationId, Guid passkeyId, string name);

    // ── Snapshot runs ─────────────────────────────────────────────────────────
    void SnapshotRunTriggered(Guid runId, string triggerSource, string? tenancyName, Guid? organisationId);
    void SnapshotRunStarted(Guid runId, string triggerSource, string? tenancyName, Guid? organisationId);
    void SnapshotRunCompleted(Guid runId, int subscriptions, int resources, int costRows, int utilisationRows, Guid? organisationId);
    void SnapshotRunFailed(Guid runId, string error, Guid? organisationId);
    void SnapshotRunPurged(Guid runId, Guid organisationId, Guid purgedByUserId);
    void SnapshotRunProcessingStarted(Guid runId, int subscriptions, Guid? organisationId);
    void SnapshotRunProcessingCompleted(Guid runId, int subscriptions, int resources, int costRows, int utilisationRows, Guid? organisationId);
    void SnapshotRunProcessingFailed(Guid runId, string error, Guid? organisationId);

    // ── Tenancies ─────────────────────────────────────────────────────────────
    void TenancyCreated(Guid tenancyId, string tenancyName, Guid organisationId, Guid createdByUserId);
    void TenancyDeleted(Guid tenancyId, string tenancyName, Guid organisationId, Guid deletedByUserId);

    // ── Reports ───────────────────────────────────────────────────────────────
    void ReportCreated(Guid reportId, string name, Guid organisationId, Guid createdByUserId);
    void ReportRunTriggered(Guid reportId, string name, Guid runId, Guid organisationId, Guid triggeredByUserId);
    void ReportDeleted(Guid reportId, string name, Guid organisationId, Guid deletedByUserId);

    // ── Budgets ───────────────────────────────────────────────────────────────
    void BudgetCreated(Guid budgetId, string? name, string scope, Guid organisationId, Guid createdByUserId);
    void BudgetUpdated(Guid budgetId, string? name, Guid organisationId, Guid updatedByUserId);
    void BudgetDeleted(Guid budgetId, string? name, Guid organisationId, Guid deletedByUserId);

    // ── Tenancy Events ────────────────────────────────────────────────────────
    void TenancyEventCreated(Guid eventId, string title, Guid tenancyId, Guid organisationId, Guid createdByUserId);
    void TenancyEventUpdated(Guid eventId, string title, Guid tenancyId, Guid organisationId, Guid updatedByUserId);
    void TenancyEventDeleted(Guid eventId, string title, Guid tenancyId, Guid organisationId, Guid deletedByUserId);

    // ── Anomalies ─────────────────────────────────────────────────────────────
    void AnomalyRaised(Guid anomalyId, string resourceName, string severity, Guid? organisationId);
    void AnomalyAcknowledged(Guid anomalyId, Guid organisationId, Guid userId);

    // ── Insights (recommendations) ────────────────────────────────────────────
    void InsightRaised(Guid insightId, string resourceName, string category, Guid? organisationId);
    void InsightActionTaken(Guid insightId, string action, Guid organisationId, Guid userId);

    // ── Webhooks ──────────────────────────────────────────────────────────────
    void WebhookCreated(Guid webhookId, string name, Guid tenancyId, Guid organisationId, Guid createdByUserId);
    void WebhookUpdated(Guid webhookId, string name, Guid tenancyId, Guid organisationId, Guid updatedByUserId);
    void WebhookDeleted(Guid webhookId, string name, Guid tenancyId, Guid organisationId, Guid deletedByUserId);
    void WebhookDeliveryAttempted(Guid webhookId, string eventType, int attemptNumber, bool success, Guid? organisationId);
}
