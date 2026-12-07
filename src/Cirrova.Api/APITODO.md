# Public API — Design & Implementation TODO

## Design principles

- Root path: `/api/public/v1`
- Auth: `X-Api-Key` header only. The `ApiKey` scheme is already implemented and org-scoped.
  A dedicated `PublicApi` authorization policy should be added that accepts **only** the `ApiKey`
  scheme, rejecting JWT bearer. This makes the public API surface explicit and prevents accidental
  JWT access leaking through.
- API keys are org-scoped. All access checks must verify the requested resource (tenancy,
  subscription, etc.) belongs to the authenticated org — not just that the user has membership.
- Tenancy access: org owners see all tenancies; other API key holders see only tenancies they are
  members of (same logic as the existing `TenancyAccessHelper`).
- Write access: inherits tenancy role (Admin or Editor). Read-only API keys are a future concern;
  for now, all keys carry the key holder's role claims.
- Pagination: all list endpoints should support `?page=1&pageSize=50` (default 50, max 200).
  Return a consistent envelope: `{ "data": [...], "page": 1, "pageSize": 50, "total": 123 }`.
- Error format: all errors return `{ "error": "Human-readable message" }` with an appropriate
  HTTP status code. Never return ASP.NET problem details or stack traces.
- Endpoint files: create a dedicated `/Endpoints/Public/` folder. One file per resource group,
  registered via a single `MapPublicApiV1Endpoints` extension in Program.cs.
- Avoid code sharing with internal endpoints at the route level. Shared repositories, access
  helpers, and projections are fine — shared MapGroup registrations are not. Duplication is
  acceptable in the interim.

---

## Auth policy to add

In `AuthExtensions.cs`, add:

```csharp
options.AddPolicy("PublicApi", policy => policy
    .AddAuthenticationSchemes("ApiKey")
    .RequireAuthenticatedUser());
```

Apply `.RequireAuthorization("PublicApi")` to the entire `/api/public/v1` MapGroup.

---

## Endpoints

### Organisation

| Method | Path | Description |
|--------|------|-------------|
| GET | `/organisation` | Returns the authenticated org's name and tenancy count. API keys are org-scoped so no id param is needed. |

---

### Tenancies

| Method | Path | Description |
|--------|------|-------------|
| GET | `/tenancies` | List tenancies accessible to the API key holder. |
| GET | `/tenancies/{tenancy_id}` | Get tenancy details. |

---

### Subscriptions

| Method | Path | Description |
|--------|------|-------------|
| GET | `/tenancies/{tenancy_id}/subscriptions` | List all Azure subscriptions in the tenancy. |
| GET | `/tenancies/{tenancy_id}/subscriptions/{subscription_id}` | Get a subscription by id. |

---

### Resource Groups

| Method | Path | Description |
|--------|------|-------------|
| GET | `/tenancies/{tenancy_id}/resource-groups` | List all resource groups in the tenancy. Query param: `?subscriptionId=` to filter by subscription. |
| GET | `/tenancies/{tenancy_id}/resource-groups/{resource_group_id}` | Get a resource group by id. |

---

### Resources

| Method | Path | Description |
|--------|------|-------------|
| GET | `/tenancies/{tenancy_id}/resources` | List all resources in the tenancy. |
| GET | `/tenancies/{tenancy_id}/resources/{resource_id}` | Get a resource by id. |

Query params for list:
- `?subscriptionId=`
- `?resourceGroupId=`
- `?armResourceName=`
- `?resourceType=`

---

### Events ← implement first

Mirrors the existing `/api/tenancies/{tenancyId}/events` group but under the public path and
restricted to the `ApiKey` scheme. The existing `Project()` helper and request DTOs can be
reused or duplicated. Do not share the MapGroup registration.

| Method | Path | Description |
|--------|------|-------------|
| GET | `/tenancies/{tenancy_id}/events` | List events for a tenancy. Query params: `?from=`, `?to=`, `?category=`. |
| GET | `/tenancies/{tenancy_id}/events/{event_id}` | Get a single event. |
| POST | `/tenancies/{tenancy_id}/events` | Create an event. Requires Editor or above. Primary use case: CI/CD deploy markers. |
| PATCH | `/tenancies/{tenancy_id}/events/{event_id}` | Update an event. Requires Editor or above. |
| DELETE | `/tenancies/{tenancy_id}/events/{event_id}` | Delete an event. Creator or Admin. |

**Implementation notes:**
- The existing `CanReadEventsAsync`, `HasWriteAccessAsync`, `HasAdminAccessAsync` helpers in
  `TenancyEventEndpoints.cs` can be reused (they operate on `ICurrentUser` and `IOrganisationRepository`
  which are both populated correctly by the `ApiKey` auth handler).
- `CreatedByUserId` will be the user id associated with the API key. This is fine — it is set
  correctly by the existing `ApiKeyAuthenticationHandler`.

---

### Anomalies

| Method | Path | Description |
|--------|------|-------------|
| GET | `/anomalies` | List anomalies across all accessible tenancies. |
| GET | `/anomalies/{anomaly_id}` | Get anomaly by id. |
| PATCH | `/anomalies/{anomaly_id}` | Update anomaly status. |

Query params for list:
- `?severity=`
- `?status=`
- `?dateRaised=` (ISO 8601)
- `?tenancyId=` (filter to a single tenancy)

---

### Insights

| Method | Path | Description |
|--------|------|-------------|
| GET | `/insights` | List insights across all accessible tenancies. |
| GET | `/insights/{insight_id}` | Get insight by id. |
| PATCH | `/insights/{insight_id}` | Update insight status. |

---

### Reports

| Method | Path | Description |
|--------|------|-------------|
| GET | `/reports` | List all report definitions for the org. |
| GET | `/reports/{report_id}` | Get report definition details. |
| GET | `/reports/{report_id}/runs` | List all executed runs of a report. |
| GET | `/reports/{report_id}/runs/{run_id}` | Get report run data (JSON). |
| GET | `/reports/{report_id}/runs/{run_id}/csv` | Download report run as CSV. |
| GET | `/reports/{report_id}/runs/{run_id}/pdf` | Download report run as PDF. |
| GET | `/reports/{report_id}/runs/{run_id}/xlsx` | Download report run as XLSX. |
| POST | `/reports/{report_id}/runs` | Execute a report and return the run id. |

**Implementation notes:**
- `POST /runs` should be async — return `202 Accepted` with a `Location` header pointing to the
  run resource. Callers can poll `GET /reports/{report_id}/runs/{run_id}` until status is complete.
- File download endpoints should set appropriate `Content-Disposition: attachment` headers and
  correct MIME types (`text/csv`, `application/pdf`, `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`).
- Access: read endpoints require tenancy read access; POST requires Editor or above.

---

### Users

| Method | Path | Description |
|--------|------|-------------|
| GET | `/users` | List all users in the org. |
| GET | `/users/{user_id}` | Get user details. |
| POST | `/users` | Invite a user to the org. |
| PATCH | `/users/{user_id}` | Update a user (role, display name, etc.). |
| GET | `/tenancies/{tenancy_id}/users` | List users attached to a specific tenancy. |

**Implementation notes:**
- All user endpoints are org-scoped. A key holder cannot see or modify users outside their org.
- POST invite should mirror the existing invite flow; returns `202 Accepted` if the invite is queued.
- Requires org owner or platform admin; regular members should receive `403`.

---

### Tenancy Management

Extends the existing tenancy read endpoints with write operations and snapshot management.

| Method | Path | Description |
|--------|------|-------------|
| POST | `/tenancies` | Create a new tenancy. Requires org owner. |
| GET | `/tenancies/{tenancy_id}/snapshots` | List snapshot runs for a tenancy. |
| POST | `/tenancies/{tenancy_id}/snapshots` | Trigger a snapshot collection run. |

Query params for `POST /tenancies/{tenancy_id}/snapshots`:
- `?deepHistory=true` — triggers a 30-day historical collection run instead of a standard snapshot.

**Implementation notes:**
- `POST /tenancies/{tenancy_id}/snapshots` is an async trigger — return `202 Accepted`. The
  `deepHistory` run is significantly more expensive; consider whether it should be
  rate-limited (e.g. once per 24 hours).
- Snapshot list should include status (pending/running/complete/failed), triggered-at, and completed-at.

---

## Documentation

- Add `Scalar.AspNetCore` NuGet package
- Serve Scalar UI at `/api/public/docs` — scoped to the `PublicApi` tag group only so internal
  endpoints are not exposed
- Publish raw OpenAPI spec at `/api/public/v1/openapi.json`
- Register the `X-Api-Key` security scheme in the OpenAPI document so Scalar renders the
  Authorize input correctly
- Annotate all public endpoints with `.WithTags("PublicApi")`, `.WithSummary()`, and
  `.WithDescription()` — these feed directly into the spec

---

## Implementation order

1. ✅ Add `PublicApi` auth policy to `AuthExtensions.cs`
2. ✅ Create `/Endpoints/Public/` folder and register `MapPublicApiV1Endpoints` in `Program.cs`
3. ✅ **Events** — `PublicEventEndpoints.cs`
4. ✅ Tenancies + Organisation + Tenancy Management — `PublicTenancyEndpoints.cs`, `PublicOrganisationEndpoints.cs`
5. ✅ Subscriptions + Resource Groups + Resources — `PublicResourceEndpoints.cs`
6. ✅ Anomalies — `PublicAnomalyEndpoints.cs`
7. ✅ Insights — `PublicInsightEndpoints.cs`
8. ✅ Reports — `PublicReportEndpoints.cs`
9. ✅ Users — `PublicUserEndpoints.cs`

### Remaining / known gaps

- Single-item `GET /anomalies/{id}` and `GET /insights/{id}` currently scan up to 1000 items
  client-side because `ICostAnomalyRepository` and `IRecommendationRepository` do not expose
  `GetByIdAsync`. Add these methods to both interfaces and their EF implementations.
- ✅ Documentation: Scalar UI at `/api/public/docs`, raw OpenAPI spec at `/api/public/v1/openapi.json`,
  X-Api-Key security scheme registered, endpoints filtered to `PublicApi` tag.

