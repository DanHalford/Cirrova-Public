using Cirrova.Core.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Logging;

/// <summary>
/// Writes structured audit events via <see cref="ILogger"/>. Serilog picks these up and
/// routes them to the ADX sink. The <c>OrganisationId</c>, <c>UserId</c>, <c>EventType</c>,
/// <c>IpAddress</c>, and <c>UserAgent</c> scope properties are mapped to dedicated ADX columns.
/// IP address and user agent are captured automatically from the ambient HTTP request when present.
/// </summary>
public sealed class AuditLogger(
    ILogger<AuditLogger> logger,
    IHttpContextAccessor httpContextAccessor) : IAuditLogger
{
    // ── Auth ──────────────────────────────────────────────────────────────────

    public void UserLoggedIn(Guid userId, string email, Guid organisationId, string method)
    {
        using (Scope(organisationId, userId, "UserLoggedIn"))
            logger.LogInformation("User {Email} logged in via {Method}", email, method);
    }

    public void UserLoginFailed(string email, string reason)
    {
        using (Scope(eventType: "UserLoginFailed"))
            logger.LogWarning("Login failed for {Email}: {Reason}", email, reason);
    }

    // ── API keys ──────────────────────────────────────────────────────────────

    public void ApiKeyCreated(Guid apiKeyId, string keyPrefix, string name, Guid organisationId, Guid createdByUserId)
    {
        using (Scope(organisationId, createdByUserId, "ApiKeyCreated"))
            logger.LogInformation("API key {KeyName} (prefix:{KeyPrefix}, id:{ApiKeyId}) created", name, keyPrefix, apiKeyId);
    }

    public void ApiKeyRevoked(Guid apiKeyId, string keyPrefix, string name, Guid organisationId, Guid revokedByUserId)
    {
        using (Scope(organisationId, revokedByUserId, "ApiKeyRevoked"))
            logger.LogInformation("API key {KeyName} (prefix:{KeyPrefix}, id:{ApiKeyId}) revoked", name, keyPrefix, apiKeyId);
    }

    public void ApiKeyUsed(Guid apiKeyId, string keyPrefix, Guid organisationId, string path)
    {
        using (Scope(organisationId, eventType: "ApiKeyUsed"))
            logger.LogInformation("API key {KeyPrefix} (id:{ApiKeyId}) used for {Path}", keyPrefix, apiKeyId, path);
    }

    public void ApiKeyAuthFailed(string? keyPrefix, string reason, string path)
    {
        using (Scope(eventType: "ApiKeyAuthFailed"))
            logger.LogWarning("API key auth failed (prefix:{KeyPrefix}) on {Path}: {Reason}", keyPrefix, path, reason);
    }

    // ── Organisations ─────────────────────────────────────────────────────────

    public void OrganisationCreated(Guid organisationId, string name, Guid createdByUserId)
    {
        using (Scope(organisationId, createdByUserId, "OrganisationCreated"))
            logger.LogInformation("Organisation {OrganisationName} created", name);
    }

    public void OrganisationRenamed(Guid organisationId, string oldName, string newName, Guid renamedByUserId)
    {
        using (Scope(organisationId, renamedByUserId, "OrganisationRenamed"))
            logger.LogInformation("Organisation renamed from {OldName} to {NewName}", oldName, newName);
    }

    public void OrganisationDeleted(Guid organisationId, string name, Guid deletedByUserId)
    {
        using (Scope(organisationId, deletedByUserId, "OrganisationDeleted"))
            logger.LogInformation("Organisation {OrganisationName} deleted", name);
    }

    public void OrganisationSsoConfigChanged(Guid organisationId, string action, Guid changedByUserId)
    {
        using (Scope(organisationId, changedByUserId, "OrganisationSsoConfigChanged"))
            logger.LogInformation("SSO configuration {Action}", action);
    }

    public void OrganisationLogoChanged(Guid organisationId, string action, Guid changedByUserId)
    {
        using (Scope(organisationId, changedByUserId, "OrganisationLogoChanged"))
            logger.LogInformation("Organisation logo {Action}", action);
    }

    public void OrganisationMfaEnforcementChanged(Guid organisationId, bool enforced, Guid changedByUserId)
    {
        using (Scope(organisationId, changedByUserId, "OrganisationMfaEnforcementChanged"))
            logger.LogInformation("MFA enforcement set to {Enforced}", enforced);
    }

    // ── Users / invitations ───────────────────────────────────────────────────

    public void UserInvited(Guid organisationId, string inviteeEmail, Guid invitedByUserId, bool isNewUser)
    {
        using (Scope(organisationId, invitedByUserId, "UserInvited"))
            logger.LogInformation("{InviteeEmail} invited (newAccount:{IsNewUser})", inviteeEmail, isNewUser);
    }

    public void InviteEmailSent(Guid organisationId, string inviteeEmail, bool success, string? error = null)
    {
        using (Scope(organisationId, eventType: "InviteEmailSent"))
        {
            if (success)
                logger.LogInformation("Invitation email sent to {InviteeEmail}", inviteeEmail);
            else
                logger.LogWarning("Invitation email failed for {InviteeEmail}: {Error}", inviteeEmail, error);
        }
    }

    public void UserRoleChanged(Guid organisationId, Guid targetUserId, bool isOwner, Guid changedByUserId)
    {
        using (Scope(organisationId, changedByUserId, "UserRoleChanged"))
            logger.LogInformation("User {TargetUserId} org owner role set to {IsOwner}", targetUserId, isOwner);
    }

    public void UserTenancyRoleChanged(Guid organisationId, Guid tenancyId, Guid targetUserId, string newRole, Guid changedByUserId)
    {
        using (Scope(organisationId, changedByUserId, "UserTenancyRoleChanged"))
            logger.LogInformation("User {TargetUserId} tenancy {TenancyId} role set to {Role}",
                targetUserId, tenancyId, newRole);
    }

    public void UserTenancyAccessRevoked(Guid organisationId, Guid tenancyId, Guid targetUserId, Guid revokedByUserId)
    {
        using (Scope(organisationId, revokedByUserId, "UserTenancyAccessRevoked"))
            logger.LogInformation("User {TargetUserId} tenancy {TenancyId} access revoked", targetUserId, tenancyId);
    }

    public void UserDeleted(Guid organisationId, Guid deletedUserId, string email, Guid deletedByUserId)
    {
        using (Scope(organisationId, deletedByUserId, "UserDeleted"))
            logger.LogInformation("User {Email} ({DeletedUserId}) removed from organisation", email, deletedUserId);
    }

    // ── MFA ───────────────────────────────────────────────────────────────────

    public void MfaEnrolled(Guid userId, Guid organisationId)
    {
        using (Scope(organisationId, userId, "MfaEnrolled"))
            logger.LogInformation("TOTP MFA enrolled");
    }

    public void MfaRemoved(Guid userId, Guid organisationId)
    {
        using (Scope(organisationId, userId, "MfaRemoved"))
            logger.LogInformation("TOTP MFA removed");
    }

    public void PasskeyRegistered(Guid userId, Guid organisationId, Guid passkeyId, string name)
    {
        using (Scope(organisationId, userId, "PasskeyRegistered"))
            logger.LogInformation("Passkey {PasskeyId} ({PasskeyName}) registered", passkeyId, name);
    }

    public void PasskeyRemoved(Guid userId, Guid organisationId, Guid passkeyId, string name)
    {
        using (Scope(organisationId, userId, "PasskeyRemoved"))
            logger.LogInformation("Passkey {PasskeyId} ({PasskeyName}) removed", passkeyId, name);
    }

    // ── Snapshot runs ─────────────────────────────────────────────────────────

    public void SnapshotRunTriggered(Guid runId, string triggerSource, string? tenancyName, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "SnapshotRunTriggered"))
            logger.LogInformation(
                "Snapshot run {RunId} triggered ({TriggerSource}, tenancy:{TenancyName})",
                runId, triggerSource, tenancyName ?? "all");
    }

    public void SnapshotRunStarted(Guid runId, string triggerSource, string? tenancyName, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "SnapshotRunStarted"))
            logger.LogInformation(
                "Snapshot run {RunId} started ({TriggerSource}, tenancy:{TenancyName})",
                runId, triggerSource, tenancyName ?? "all");
    }

    public void SnapshotRunCompleted(Guid runId, int subscriptions, int resources, int costRows, int utilisationRows, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "SnapshotRunCompleted"))
            logger.LogInformation(
                "Snapshot run {RunId} completed: {SubscriptionCount} subscription(s), {ResourceCount} resource(s), {CostRows} cost row(s), {UtilisationRows} utilisation row(s)",
                runId, subscriptions, resources, costRows, utilisationRows);
    }

    public void SnapshotRunFailed(Guid runId, string error, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "SnapshotRunFailed"))
            logger.LogError("Snapshot run {RunId} failed: {Error}", runId, error);
    }

    public void SnapshotRunPurged(Guid runId, Guid organisationId, Guid purgedByUserId)
    {
        using (Scope(organisationId, purgedByUserId, "SnapshotRunPurged"))
            logger.LogInformation("Snapshot run {RunId} purged", runId);
    }

    public void SnapshotRunProcessingStarted(Guid runId, int subscriptions, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "SnapshotRunProcessingStarted"))
            logger.LogInformation(
                "Snapshot run {RunId} post-processing started: {SubscriptionCount} subscription(s) to evaluate",
                runId, subscriptions);
    }

    public void SnapshotRunProcessingCompleted(Guid runId, int subscriptions, int resources, int costRows, int utilisationRows, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "SnapshotRunProcessingCompleted"))
            logger.LogInformation(
                "Snapshot run {RunId} post-processing completed: {SubscriptionCount} subscription(s), {ResourceCount} resource(s), {CostRows} cost row(s), {UtilisationRows} utilisation row(s)",
                runId, subscriptions, resources, costRows, utilisationRows);
    }

    public void SnapshotRunProcessingFailed(Guid runId, string error, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "SnapshotRunProcessingFailed"))
            logger.LogError("Snapshot run {RunId} post-processing failed: {Error}", runId, error);
    }

    // ── Tenancies ─────────────────────────────────────────────────────────────

    public void TenancyCreated(Guid tenancyId, string tenancyName, Guid organisationId, Guid createdByUserId)
    {
        using (Scope(organisationId, createdByUserId, "TenancyCreated"))
            logger.LogInformation("Tenancy {TenancyName} (id:{TenancyId}) added", tenancyName, tenancyId);
    }

    public void TenancyDeleted(Guid tenancyId, string tenancyName, Guid organisationId, Guid deletedByUserId)
    {
        using (Scope(organisationId, deletedByUserId, "TenancyDeleted"))
            logger.LogInformation("Tenancy {TenancyName} (id:{TenancyId}) removed", tenancyName, tenancyId);
    }

    // ── Reports ───────────────────────────────────────────────────────────────

    public void ReportCreated(Guid reportId, string name, Guid organisationId, Guid createdByUserId)
    {
        using (Scope(organisationId, createdByUserId, "ReportCreated"))
            logger.LogInformation("Report {ReportName} (id:{ReportId}) created", name, reportId);
    }

    public void ReportRunTriggered(Guid reportId, string name, Guid runId, Guid organisationId, Guid triggeredByUserId)
    {
        using (Scope(organisationId, triggeredByUserId, "ReportRunTriggered"))
            logger.LogInformation("Report {ReportName} (id:{ReportId}) run {RunId} triggered", name, reportId, runId);
    }

    public void ReportDeleted(Guid reportId, string name, Guid organisationId, Guid deletedByUserId)
    {
        using (Scope(organisationId, deletedByUserId, "ReportDeleted"))
            logger.LogInformation("Report {ReportName} (id:{ReportId}) deleted", name, reportId);
    }

    // ── Budgets ───────────────────────────────────────────────────────────────

    public void BudgetCreated(Guid budgetId, string? name, string scope, Guid organisationId, Guid createdByUserId)
    {
        using (Scope(organisationId, createdByUserId, "BudgetCreated"))
            logger.LogInformation("Budget {BudgetName} (id:{BudgetId}, scope:{Scope}) created", name, budgetId, scope);
    }

    public void BudgetUpdated(Guid budgetId, string? name, Guid organisationId, Guid updatedByUserId)
    {
        using (Scope(organisationId, updatedByUserId, "BudgetUpdated"))
            logger.LogInformation("Budget {BudgetName} (id:{BudgetId}) updated", name, budgetId);
    }

    public void BudgetDeleted(Guid budgetId, string? name, Guid organisationId, Guid deletedByUserId)
    {
        using (Scope(organisationId, deletedByUserId, "BudgetDeleted"))
            logger.LogInformation("Budget {BudgetName} (id:{BudgetId}) deleted", name, budgetId);
    }

    // ── Tenancy Events ────────────────────────────────────────────────────────

    public void TenancyEventCreated(Guid eventId, string title, Guid tenancyId, Guid organisationId, Guid createdByUserId)
    {
        using (Scope(organisationId, createdByUserId, "TenancyEventCreated"))
            logger.LogInformation("Event marker {Title} (id:{EventId}) created for tenancy {TenancyId}", title, eventId, tenancyId);
    }

    public void TenancyEventUpdated(Guid eventId, string title, Guid tenancyId, Guid organisationId, Guid updatedByUserId)
    {
        using (Scope(organisationId, updatedByUserId, "TenancyEventUpdated"))
            logger.LogInformation("Event marker {Title} (id:{EventId}) updated for tenancy {TenancyId}", title, eventId, tenancyId);
    }

    public void TenancyEventDeleted(Guid eventId, string title, Guid tenancyId, Guid organisationId, Guid deletedByUserId)
    {
        using (Scope(organisationId, deletedByUserId, "TenancyEventDeleted"))
            logger.LogInformation("Event marker {Title} (id:{EventId}) deleted from tenancy {TenancyId}", title, eventId, tenancyId);
    }

    // ── Anomalies ─────────────────────────────────────────────────────────────

    public void AnomalyRaised(Guid anomalyId, string resourceName, string severity, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "AnomalyRaised"))
            logger.LogInformation("Cost anomaly raised for {ResourceName} ({Severity}) — id:{AnomalyId}",
                resourceName, severity, anomalyId);
    }

    public void AnomalyAcknowledged(Guid anomalyId, Guid organisationId, Guid userId)
    {
        using (Scope(organisationId, userId, "AnomalyAcknowledged"))
            logger.LogInformation("Cost anomaly {AnomalyId} acknowledged", anomalyId);
    }

    // ── Insights (recommendations) ────────────────────────────────────────────

    public void InsightRaised(Guid insightId, string resourceName, string category, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "InsightRaised"))
            logger.LogInformation("Insight raised for {ResourceName} ({Category}) — id:{InsightId}",
                resourceName, category, insightId);
    }

    public void InsightActionTaken(Guid insightId, string action, Guid organisationId, Guid userId)
    {
        using (Scope(organisationId, userId, "InsightActionTaken"))
            logger.LogInformation("Insight {InsightId} action: {Action}", insightId, action);
    }

    // ── Webhooks ──────────────────────────────────────────────────────────────

    public void WebhookCreated(Guid webhookId, string name, Guid tenancyId, Guid organisationId, Guid createdByUserId)
    {
        using (Scope(organisationId, createdByUserId, "WebhookCreated"))
            logger.LogInformation("Webhook {WebhookName} (id:{WebhookId}) created for tenancy {TenancyId}", name, webhookId, tenancyId);
    }

    public void WebhookUpdated(Guid webhookId, string name, Guid tenancyId, Guid organisationId, Guid updatedByUserId)
    {
        using (Scope(organisationId, updatedByUserId, "WebhookUpdated"))
            logger.LogInformation("Webhook {WebhookName} (id:{WebhookId}) updated for tenancy {TenancyId}", name, webhookId, tenancyId);
    }

    public void WebhookDeleted(Guid webhookId, string name, Guid tenancyId, Guid organisationId, Guid deletedByUserId)
    {
        using (Scope(organisationId, deletedByUserId, "WebhookDeleted"))
            logger.LogInformation("Webhook {WebhookName} (id:{WebhookId}) deleted from tenancy {TenancyId}", name, webhookId, tenancyId);
    }

    public void WebhookDeliveryAttempted(Guid webhookId, string eventType, int attemptNumber, bool success, Guid? organisationId)
    {
        using (Scope(organisationId, eventType: "WebhookDeliveryAttempted"))
            logger.LogInformation(
                "Webhook {WebhookId} delivery attempt {AttemptNumber} for event {EventType}: {Result}",
                webhookId, attemptNumber, eventType, success ? "delivered" : "failed");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private IDisposable? Scope(Guid? organisationId = null, Guid? userId = null, string? eventType = null)
    {
        var dict = new Dictionary<string, object?>();
        if (organisationId.HasValue) dict["OrganisationId"] = organisationId.Value;
        if (userId.HasValue)         dict["UserId"]         = userId.Value;
        if (eventType is not null)   dict["EventType"]      = eventType;

        // Automatically capture request metadata when running in an HTTP context.
        var ctx = httpContextAccessor.HttpContext;
        if (ctx is not null)
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString();
            if (ip is not null) dict["IpAddress"] = ip;

            var ua = ctx.Request.Headers.UserAgent.FirstOrDefault();
            if (!string.IsNullOrEmpty(ua)) dict["UserAgent"] = ua;
        }

        return logger.BeginScope(dict);
    }
}
