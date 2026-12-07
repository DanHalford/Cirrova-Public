# Giving Cirrova access to Azure

Cirrova reads your Azure estate; it never changes it. For each Azure tenant you connect, it needs an identity with read access to the subscriptions it should monitor.

## Roles

Assign these roles at the scope you want monitored: a management group (covers every subscription below it), or individual subscriptions.

| Role | Used for |
| --- | --- |
| **Reader** | Resource inventory and Azure Monitor metrics. |
| **Cost Management Reader** | Daily cost data. |

Cirrova collects every enabled subscription the identity can see, so the scope of these assignments decides what is monitored. You can switch individual subscriptions off in the tenant's settings in Cirrova.

## Identity options

When adding a tenant under **Organisation Settings → Tenants**, choose one of the following.

### Service principal with a client secret

1. In Microsoft Entra ID, create an app registration (single tenant, no redirect URI).
2. Under **Certificates & secrets**, create a client secret and copy its value.
3. Assign the roles above to the app registration.
4. In Cirrova, enter the tenant ID, the application (client) ID and the secret.

Client secrets expire. Cirrova tests credentials every 6 hours and emails the organisation owners and tenant administrators when one stops working.

### Managed identity

Only when Cirrova itself runs in Azure (App Service, Container Apps, a VM) with a **system-assigned** managed identity. Assign the roles to that identity. User-assigned identities are not supported for tenant access yet. A managed identity belongs to one tenant, so use service principals for any other tenants.

## Several tenants

Each tenant needs its own identity (an app registration in that tenant, or a multi-tenant app consented there). Add each one as a separate tenant in Cirrova.
