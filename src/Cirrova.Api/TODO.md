# Cirrova TODOs

## Standing checks

**Do not remove the items in this section — they are recurring rules, not one-off tasks.**

### Route authorisation check

Any change that adds, moves, or alters an API route — especially one taking an ID in the path — must be checked for cross-organisation access before it is considered done.

For every affected route, confirm the path ID is resolved against something scoped to the caller, not just looked up by GUID. One of:

- the loaded entity's `OrganisationId` is compared to `currentUser.OrganisationId` (or, for the organisation routes, to the org in the path the caller has been shown to own);
- `TenancyAccessHelper.GetAllowedTenancyIdsAsync` is passed into the repository query;
- `TenancyAccessHelper.IsTenancyInCurrentOrgAsync` gates the route before any role check;
- the row is scoped to `currentUser.UserId` (favourites, API keys).

Specific things that have gone wrong before and are easy to reintroduce:

- **`IsOrgOwner` is a role check, not an organisation check.** `if (currentUser.IsOrgOwner) return true;` placed *before* the org boundary check grants an owner of one organisation access to another. The boundary check always comes first. This was the cause of every hole found in the September 2026 audit.
- **Resolving an entity by GUID with no scoping at all.** Every `/api/tenancies/{id}` route did this.
- **Calling an unscoped repository method from a user-facing endpoint.** `ICostAnomalyRepository.ResolveAsync(IEnumerable<Guid>)` is for the detector; user-facing callers need the scoped overload.
- **A pair of endpoints where only one side checks.** The tenancy-access grant verified the tenancy belonged to the org; the revoke did not.

Failing closed should return `NotFound`, not `Forbid`, so the response does not confirm that an inaccessible record exists. The UI must render a not-found state rather than an empty skeleton — `showNotFoundPage` in `wwwroot/js/api.js`.

## Self-hosted conversion

Converting the former commercial SaaS into the open-source self-hosted build. Do the phases in this order: the database model must be final (phases 1–2b and 5) before the PostgreSQL `InitialCreate` migration is generated. No data is migrated from the old platform — fresh installs only.

- [x] **Phase 0 — Scaffold.** Repository created from the private source, Apache-2.0 licence, README, CONTRIBUTING, SECURITY, example dev config.
- [x] **Phase 1 — Remove licensing and demo mode.** Done: signed licence file and generator, per-org `Saas*` plans/trials and every gate, `LicenceEnforcementMiddleware`, trial/expiry background services, upgrade-token, platform-key auth and `POST /api/platform/organisations`, licence UI, demo engine. Retention is now `Cirrova:Retention:Days` (off by default). The `Saas*` and `IsDemo` columns are gone from the model; the PostgreSQL `InitialCreate` (phase 3) picks this up.
- [x] **Phase 2 — Remove Beacon.** Removed `IBeaconWebhookService`, `Infrastructure/Beacon/`, its registration and startup resolve, and every call site (sign-in, first ingestion, org create, member invite/promote/remove, tenancy create/delete). The background credential test on tenancy create existed only to feed the Beacon payload and went with it; `CountCompletedForOrganisationAsync` and `EndpointHelpers.SplitDisplayName` were Beacon-only and are gone. Removed `POST /api/support/cases` and the support-case modal. The sidebar Help menu now always links to the GitHub README and Issues; `Cirrova:WebsiteUrl` is dropped. (The "Send to Beacon" admin action and `beacon-import` route went in phase 1.)
- [x] **Phase 2b — Single organisation.** The `Organisation` table holds the one row created by first-run `/register` (409 afterwards; now audited as `OrganisationCreated`). Sign-in always resolves the user's single membership: `/login/select-org`, `/switch-org`, the org-pending token, `ChooseOrg`, the org switcher and `OrganisationId` on login requests are gone. Removed org list/create (`GET`/`POST /api/organisations`), the platform organisations/stats/runs/rebalance routes and their repo methods, and platform-admin bypasses on the member routes. `User.IsPlatformAdmin` and the `platform_admin` claim are gone; install-wide admin routes use the `OrgOwner` policy, which re-checks ownership in the database. Email and Infrastructure moved to Organisation Settings; the platform activity log replaced the org one (with a "System events only" filter) and `LogEndpoints` was removed. Platform Overview, Organisations, Snapshots and Snapshot schedules pages were dropped (org Snapshots covers runs). Owners can now rename the organisation in General settings, and the org logo shows in the sidebar. `/me/memberships` stays: the Roles, Users and Tenants pages use it for tenancy roles. Multiple Azure tenancies per org stay.
- [x] **Phase 5 — Generic OIDC SSO.** `OidcConfiguration` reads install-wide `Cirrova:Oidc:*` (Authority, ClientId, ClientSecret, DisplayName, Scopes, CallbackPath, EmailClaim, NameClaim, RequireVerifiedEmail, RequireHttpsMetadata); the `Oidc` scheme uses code flow + PKCE with issuer validation. Routes are now `/api/auth/sso/login` and `/sso/finalize`; `/sso/status` returns `enabled` and `displayName`. `User.EntraObjectId` → `ExternalIssuer` + `ExternalSubject` (unique pair); first sign-in links by email only when the provider verifies it, and a linked account is never re-linked. Removed `OrganisationSsoConfig` (model, configuration, DbSet, repository methods, audit event), the `/api/organisations/{id}/sso` routes and the org SSO page. Inviting an SSO-only user is refused when SSO is off. Setup guide in `docs/SingleSignOn.md`. No JIT provisioning.
- [x] **Phase 3 — PostgreSQL.** Npgsql provider with `EnableRetryOnFailure` (the tenancy delete transaction runs inside an execution strategy). SQL Server column types, `GETUTCDATE()` defaults and bracketed filters are gone; `nvarchar(max)`/`varbinary(max)` became `text`/`bytea`. Tag key/value columns (resource tags, required tags, budget tag scope) are `citext`, replacing the case-insensitive collation. The resource name and resource-type searches use `ILIKE` with escaped wildcards (`LikePattern`). `ResourceCostSummary` is now a `ToSqlQuery` built from every concrete resource table, so it needs no migration and covers the AKS, Cosmos DB, Kusto, Cognitive Services and Function App tables the old view missed. A `UtcDateTimeConverter` convention marks every `DateTime` as UTC for `timestamptz`. The SQL Server migrations and snapshot are deleted: the owner generates the PostgreSQL `InitialCreate`. Connection strings default to a local `cirrova` database. `TagQueryTranslationTests` runs against Npgsql, with new tests for `ILIKE`, the cost summary SQL, `citext` and the UTC converter.
- [ ] **String comparisons after the collation change.** SQL Server's default collation made every string `==` case-insensitive; PostgreSQL does not. Emails and slugs are lowercased on write, ARM IDs at collection, and tag columns are `citext`. Review the remaining `==` filters on user-supplied strings (resource type, location, subscription) when touching those queries.
- [x] **Phase 4 — TimescaleDB.** Metrics and the application/audit log now live in PostgreSQL: `ResourceMetricDataPoints` (key `ResourceArmId, MetricName, PeriodStart`) and `ApplicationLogs` (key `Id, Timestamp`, `jsonb` properties, `uuid` org/user IDs). `PgResourceMetricDataPointRepository` streams rows with binary COPY into a staging table and merges with `INSERT … ON CONFLICT DO UPDATE`; reads are EF queries. `PostgresLogSink` (Serilog, binary COPY, its own logger-free `NpgsqlDataSource` so its writes are not logged back into it) replaces the ADX sink; `IApplicationLogRepository` replaces the inline KQL behind `/api/admin/platform/logs`. `TimescaleInitializer`, run by `TimeSeriesMaintenanceBackgroundService` at startup and daily, turns both tables into hypertables with compression and retention policies when the extension can be enabled; otherwise the service deletes expired rows daily. Settings: `Cirrova:TimeSeries:MetricRetentionDays` (180), `LogRetentionDays` (90), `CompressAfterDays` (7). Removed `AdxOptions`, the Kusto client packages, the Kusto `TokenCredential`, the ADX infrastructure card and `POST /api/admin/platform/infrastructure/test/adx`; the Infrastructure page shows the TimescaleDB version and retention instead. Not yet run against a live TimescaleDB: cover the initializer and upsert in the Phase 7 Testcontainers tests.
- [x] **Phase 6 — Optional Azure services.** Key Vault loads only when `KeyVaultUri` is set (the shipped placeholder is gone); otherwise configuration comes from appsettings and environment variables. Data-protection keys live in the database (`DataProtectionKeys`, `PersistKeysToDbContext`), replacing the Blob key store. Report files go to local disk (`Cirrova:Storage:LocalPath`, default `data/reports`, with a path-escape guard) unless `Cirrova:Storage:ConnectionString` selects Blob Storage; CSV downloads now stream through the app for both backends, so `GET /api/reports/{id}/runs/{runId}/download` (JSON SAS link) became `GET …/download/csv`, and the public `/csv` route streams instead of redirecting. Email uses SMTP via MailKit (`Cirrova:Email:Smtp:*`) or Microsoft Graph (`TenantId`/`ClientId`/`ClientSecret`), chosen by `Cirrova:Email:Provider` or automatically; the Email and Infrastructure settings pages show the transport. Email template images are served from this install via `{{asset_base_url}}` = `Cirrova:Platform:AppUrl`. The `ManagedIdentity` tenancy credential type stays: it works for installs hosted in Azure.
- [ ] **Email images.** Template logos are SVG, which Gmail and Outlook desktop do not display. Ship PNG versions in `wwwroot/images` and point the templates at them.
- [ ] **QuestPDF licence.** Reports use QuestPDF under its Community licence, which is free only for individuals, non-profits, FOSS projects and organisations under US$1M annual revenue. Larger self-hosters would need their own QuestPDF licence. Either document this clearly (README, report settings) and make the licence type configurable, or replace PDF generation with a permissively licensed library.
- [ ] **Collection schedule setting.** The organisation's `ScheduleIntervalHours` (default 6) and `ScheduleOffsetMinutes` (0) are no longer editable anywhere now the platform Snapshot schedules page is gone. Add them to General settings, or move them to `Cirrova:Collection:*` config.
- [x] **Phase 7 — Packaging and docs.** Multi-stage, multi-arch `Dockerfile` (non-root, `/app/data` volume, cross-compiled build stage), `.dockerignore`, `docker-compose.yml` (app + `timescale/timescaledb:latest-pg17`) and `.env.example`. First-run setup page `/setup` with `GET /api/auth/setup`; `POST /api/auth/register` is rate-limited and requires `Cirrova:Setup:Token` when set; the login page redirects to setup on a fresh install. Health probes `/health/live` and `/health/ready` (database). Migrations apply on start-up in every environment unless `Cirrova:Database:MigrateOnStartup=false`. Forwarded headers via the built-in `ASPNETCORE_FORWARDEDHEADERS_ENABLED`. `tests/Cirrova.IntegrationTests` (Testcontainers, PostgreSQL + TimescaleDB; gated by `CIRROVA_INTEGRATION_TESTS=1`) covers the Timescale initializer, metric upsert, the log sink and repository, `citext`, the cost summary SQL and the data-protection table. `.github/workflows/ci.yml` builds, runs all tests, and builds the image (pushed to GHCR on `main` and `v*` tags). Docs: `docs/SelfHosting.md`, `docs/AzureAccess.md`, README and CONTRIBUTING.
- [x] **First-run wizard.** With no connection string (and no Key Vault), `Program` first runs a setup-mode host (`FirstRun/FirstRunHost.cs`) on the normal port that serves only `wwwroot/first-run/` and `/api/first-run/*` (status, verify, database/test, smtp/test, complete), guarded by a setup code printed to the console (or `Cirrova:Setup:Token`). It collects the PostgreSQL connection (test, optional `CREATE DATABASE`, TimescaleDB and existing-install detection, CREATE-privilege check), the public address and optional SMTP, writes them to the settings file (`CirrovaSettingsFile`, `data/cirrova.json` or `CIRROVA_SETTINGS_FILE`; between appsettings and environment variables; atomic, mode 600) and stops; the full app then starts in-process, applies migrations and hands over to `/setup`, which reuses the same code. The full app also generates and saves `Jwt:SigningKey` when missing. `appsettings.json` no longer has a default connection string. Compose prefills the wizard (`Cirrova:FirstRun:Database:*`) instead of passing the connection string and JWT key.
- [ ] **Finish testing the first-run wizard.** Done locally against TimescaleDB (`dotnet run`): setup code, connection test, `CREATE DATABASE`, save, restart into the full app, `InitialCreate` applied, hypertables created, hand-over to `/setup` with the code prefilled, owner signed in. Still untested: plain PostgreSQL without TimescaleDB, the SMTP test against a real relay, and the container (`/app/data` volume, file permissions as the non-root user).
- [ ] **Verify the container image and integration tests.** Neither has been run yet: `docker compose up --build` on a clean machine (including PDF and Excel report generation in the Linux image) and `CIRROVA_INTEGRATION_TESTS=1 dotnet test`.
- [ ] **Certificate tenancy credentials.** The tenant forms offer "Certificate", but `CredentialResolver` throws `NotImplementedException` for it. Implement it or hide the option.
- [ ] **User-assigned managed identity for tenancies.** `CredentialResolver` only supports a system-assigned identity; honour `ManagedIdentityClientId`.
- [ ] **Unused `Cirrova:Collection:CurrencyCode`.** Only displayed on the Infrastructure page; nothing reads it. Remove it or wire it up.
- [ ] **Concurrent first-run registration.** Two simultaneous `POST /api/auth/register` calls can both pass the "no organisation yet" check. Guard with a transaction or a unique constraint.

## Priority

### Passkeys
Phase 1 (registration, management, discoverable sign-in with autofill, passkey satisfies org MFA) is implemented. Outstanding:
- **Set `Cirrova:Passkeys:RpId` in production before anyone registers a passkey.** It defaults to the host of `Cirrova:Platform:AppUrl`; passkeys are bound to the RP ID permanently, so changing it later (e.g. `cirrova.example.com` → `example.com`) invalidates them all. Add `Cirrova:Passkeys:Origins` if the app is served from more than one origin.
- Not yet tested end to end against a real authenticator (Windows Hello / iCloud Keychain / Google Password Manager / a security key) — the `InitialCreate` migration is in, so this is unblocked.
- Send a security email when a passkey is added or removed.
- Removing a passkey does not require re-authentication. Consider a recent-sign-in check for remove (and for TOTP removal).
- Decide whether having a passkey should make password-only sign-in require a second factor (as TOTP does today). Currently a password still works on its own unless the org enforces MFA, in which case the user is sent back to use the passkey (`passkey_required`).
- Passkey-only (passwordless) accounts and their recovery flow — deliberately out of scope for phase 1.

### Auth hardening (found during the passkey work)
- `POST /api/auth/login` and `/login/mfa` have no rate limiting. The passkey sign-in endpoints use `RateLimitingExtensions.AnonymousAuthPolicy` (30/min per IP); apply it to the password and TOTP endpoints too, and check `RemoteIpAddress` resolves to the client behind a reverse proxy (forwarded headers).

### Security headers
- `SecurityHeadersMiddleware` sends a CSP that still allows `'unsafe-inline'` for scripts and styles, which weakens its XSS protection. To drop it from `script-src`: move the ~80 inline `onclick=`/`onchange=` attributes (Budgets, Insights, Admin/Organisations, Anomalies, Reports, …) to `addEventListener`, then put a per-request nonce on the inline `<script>` blocks (one per page plus four in `_Layout.cshtml`). `style-src 'unsafe-inline'` can stay (600+ `style=` attributes; low risk).
- Optionally self-host Bootstrap / Bootstrap Icons / Chart.js / qrcodejs (currently on jsdelivr and cdnjs) or add SRI hashes, so a CDN compromise can't inject script.

### UI
- Make the internal Cirrova tenant ID (used in Public API calls, e.g. CI/CD event recording) more visible in the UI — e.g. show it on the tenant detail page with a copy button.
- API Key Management
	- Keys should be able to be associated with specific tenancies / subscriptions or combinations of the same.

- Reporting
	- The **View Report** email notification contains what looks like a link to the report - View report → - but it's not a link at all. Make it a button to maintain consistency with other reports, and actually link it.

### Public API

See [`APITODO.md`](APITODO.md) for the full public API design and implementation plan.

### Backend
- Implement daily summary emails for users (configurable by the owner / tenancy admin), showing them their current spend, any alerts that have been triggered, and any newly-added resources, as well as a estimated monthly cost of those new resources.
- **Weekly digest follow-ups** — the Monday weekly insight/anomaly digest is implemented (`WeeklyDigestService`, `WeeklyDigestBackgroundService`, per-user opt-out on the Communications profile tab). Outstanding:
	- `IUserRepository.GetWeeklyDigestSubscribersAsync` loads every subscriber in one list each pass. Fine at current scale; page it before the user count gets large.
	- No org-level control — an owner cannot turn the digest off for their whole organisation, only each user for themselves. Add an org setting if that is wanted.
- **Reports are org-scoped, not tenancy-scoped** — report execution is now bounded to the owning organisation (`ReportExecutionService.ResolveSubscriptionScopeAsync`), and create/update reject definitions naming tenancies or subscriptions the caller cannot access. What remains is a product decision, not a hole: a report saved with *no* tenancy filter covers the whole organisation at run time, and any org member can read any report and download its results. If tenancy-level report visibility is wanted, the definition would need pinning to the creator's allowed tenancies at save time, plus a read-side filter on the list/detail routes.
- **Authorisation regression tests** — a full audit of all 95 parameterised (`/{id}`) routes was completed and the cross-organisation holes it found are fixed, but there is still no test project, so none of it is covered. Worth adding `Cirrova.Api.Tests` with a cross-org case per route family: resources, tenancies, tenancy events, budgets, org tenancy-access, and the public API equivalents.
- **Public API anomaly/insight get-by-id is capped at 1000 rows** — `PublicGetAnomaly` and `PublicGetInsight` fetch `take: 1000` and then `FirstOrDefault` in memory, so an anomaly or insight outside the first 1000 returns a spurious 404. Both repositories need a proper scoped `GetByIdAsync`. Correctness, not security — the tenancy scoping itself is sound.

## Medium Term

### Azure Reservations Tracking

Azure Reserved Instances (VMs, SQL, CosmosDB, etc.) are not surfaced by the standard ARM subscription sweep and require a separate tenant-level query. The primary value-add is expiry/renewal alerting. Blocked on having a reservation to test against.

**Data source**
- `GET /providers/Microsoft.Capacity/reservationOrders` — lists all orders for a tenant
- `GET /providers/Microsoft.Capacity/reservationOrders/{orderId}/reservations` — instances within an order
- Each order has `expiryDate` and `renewProperties` (auto-renewal flag) — maps directly to `AzureResourceBase.ExpiresAt`

**Required Azure permission**
- `Microsoft.Capacity/reservationOrders/read` at billing account or tenant root scope — not covered by standard subscription `Reader` role. Surface this as a setup requirement in the UI/docs.

**Implementation steps**
1. Add `ReservationOrderResource : AzureResourceBase` in `Cirrova.Core` — properties: SKU, term (1yr/3yr), quantity, renewal status, purchase date, expiry date
2. Add `ReservationOrderEnricher : IResourceEnricher` in `Cirrova.Infrastructure/Enrichers` — fetch order details and per-instance breakdown
3. Add `ReservationTypeFriendlyNames` entries: `microsoft.capacity/reservationorders` → "Reservation Order", `microsoft.capacity/reservationorders/reservations` → "Reservation Instance"
4. Extend `AzureCollectionService` with a dedicated reservation fetch loop — one query per `AzureTenancy`, not per subscription, inserted alongside the existing subscription sweep
5. Add `ReservationExpiring` to `AlertEventType` enum and fire it post-collection for reservations expiring within a configurable window (suggest 30/60/90 days); wire through `AlertDispatcher`
6. DB migration required for the new TPC table



### Mandatory Tag Policy and Tag-Based Reporting

**Built** (first cut): org-level mandatory tag list (`RequiredTags`, `/api/tag-policy`, Organisation Settings > Tag policy with a compliance view), normalised `ResourceTags` table kept in sync by `ResourceRepository.BulkUpsertAsync` and backfilled from the JSON `Tags` column by the migration (`OPENJSON`), `ResourceTypeTagSupport` reference list seeded at startup from Microsoft's tag-support list (admin overrides via `/api/admin/platform/tag-support`), `Missing mandatory tags` and `Resources by tag` report types (CSV/PDF/XLSX, scheduled, cross-tenant, org-scoped), tag filters on `/api/resources` now served from `ResourceTags`, and public API `GET /tag-policy` plus `GET /resources` (org-wide) and `tagKey` / `tagValue` / `missingTagKey` filters on the per-tenant resource list.

Decisions taken: an empty or blank tag value counts as missing; `hidden-link:` tags are not indexed; compliance is strict (the tag must be on the resource, not inherited from the resource group); the policy is per organisation only.

**Still to do**
- Admin UI for the tag-support overrides (API only today). Refresh the seed when Microsoft updates the list (`Tagging/resource-type-tag-support.csv`).
- Optional allowed-values list per mandatory tag; tenancy-level extra required tags; compliance trend over time; alert for newly-added non-compliant resources.
- Show excluded (non-taggable) types in report output rather than only in the UI hint.

## Long Term

- Implement resource automation. Be able to action insight recommendations from within the portal.
