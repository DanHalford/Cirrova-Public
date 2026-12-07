# Self-hosting Cirrova

Cirrova is one ASP.NET Core container plus a PostgreSQL database. TimescaleDB is recommended for the metrics and log tables but optional. Nothing else is required: Azure Key Vault, Blob Storage and Microsoft Graph mail are all optional.

## Quick start with Docker Compose

Prerequisites: Docker with the Compose plugin.

```shell
git clone <this repository> cirrova
cd cirrova
cp .env.example .env
```

Edit `.env`:

| Variable | Value |
| --- | --- |
| `POSTGRES_PASSWORD` | A strong password for the database user. Avoid `;`. |
| `JWT_SIGNING_KEY` | A random secret of at least 64 characters, e.g. `openssl rand -base64 48`. Changing it signs everyone out. |
| `CIRROVA_APP_URL` | The URL people will use, e.g. `https://cirrova.example.com`. Defaults to `http://localhost:8080`. |

Then start it:

```shell
docker compose up -d --build
```

Open `http://localhost:8080`. On first visit Cirrova shows **Set up Cirrova**. Create the organisation and its owner account there. The page disappears once setup is done.

If the server is reachable by others before you finish setup, set `Cirrova__Setup__Token` to a secret first. The setup form then asks for it, so nobody else can claim the install.

On start-up Cirrova applies its database migrations, then converts the metric and log tables to TimescaleDB hypertables (see [Metrics and logs](#metrics-and-logs)).

## Connecting Azure

Add each Azure tenant under **Organisation Settings → Tenants**. Cirrova needs read access to the subscriptions it should monitor; see [AzureAccess.md](AzureAccess.md).

## Production checklist

- **TLS.** Run Cirrova behind a reverse proxy (Caddy, nginx, Traefik, Azure Front Door and so on) that terminates HTTPS, and set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` on the container so Cirrova sees the original scheme and client IP. Only enable that when the proxy is the only way in: it trusts `X-Forwarded-*` headers from any source.
- **`CIRROVA_APP_URL`** must be the public HTTPS URL. Emails link to it, template images load from it, and passkeys are bound to its host name (or to `Cirrova:Passkeys:RpId`). Changing the passkey host later invalidates every registered passkey.
- **Secrets** go in environment variables or a secret store, never a committed file.
- **Email.** Configure SMTP so invitations, password resets and alerts are delivered (see [Email](#email)), then send a test from **Organisation Settings → Email**.
- **Backups.** Back up the PostgreSQL database (`pg_dump`, or your platform's snapshots) and the `/app/data` volume, which holds generated report files.
- **Health probes.** `GET /health/live` reports that the process is up; `GET /health/ready` also checks the database. Both return `Healthy` or `Unhealthy` and need no authentication.

## Upgrading

Pull or build the new image and restart the container. Pending database migrations are applied on start-up.

When several instances start at once, set `Cirrova__Database__MigrateOnStartup=false` and apply migrations as a separate step instead, for example with an EF Core migration bundle (`dotnet ef migrations bundle`).

## Running without Docker

Install the [.NET 10 runtime](https://dotnet.microsoft.com/download) (ASP.NET Core), publish with `dotnet publish src/Cirrova.Api -c Release -o out`, set the configuration below as environment variables, and run `dotnet out/Cirrova.Api.dll`. Kestrel listens on the URLs in `ASPNETCORE_URLS` (for example `http://localhost:8080`).

## Configuration

Settings come from `appsettings.json`, then environment variables, then Key Vault if one is configured. In environment variables, replace `:` with `__`, e.g. `Cirrova__Email__Smtp__Host`.

### Required

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings__CirrovaDb` | PostgreSQL connection string, e.g. `Host=db;Port=5432;Database=cirrova;Username=cirrova;Password=…` |
| `Jwt__SigningKey` | Secret that signs session tokens (64+ characters). |
| `Cirrova__Platform__AppUrl` | Public URL of the install, without a trailing slash. |

### General

| Setting | Default | Purpose |
| --- | --- | --- |
| `Cirrova__Setup__Token` | — | When set, first-run setup requires this value. |
| `Cirrova__Database__MigrateOnStartup` | `true` | Apply pending migrations at start-up. |
| `Cirrova__Retention__Days` | — (keep) | Delete daily costs, anomalies and completed snapshot runs older than this. |
| `Cirrova__Passkeys__RpId` | host of `AppUrl` | Domain passkeys are bound to. |
| `Cirrova__Passkeys__Origins__0` | `AppUrl` | Allowed WebAuthn origins (add `__1`, `__2` … for more). |
| `Jwt__ExpiryMinutes` | `60` | Session token lifetime. |
| `Cirrova__Collection__MaxConcurrentRuns` | `2` | Collection runs (tenants) processed in parallel. |
| `Cirrova__Collection__MaxConcurrentSubscriptions` | `1` | Subscriptions collected in parallel within a run. |

### Metrics and logs

Hourly Azure Monitor metrics (`ResourceMetricDataPoints`) and the application/audit log (`ApplicationLogs`) live in the same database. When the TimescaleDB extension is available, Cirrova makes both tables hypertables with compression and retention policies. Without it they stay ordinary tables and expired rows are deleted daily at 02:30 UTC.

The `timescale/timescaledb` image used by Docker Compose has the extension. On a managed PostgreSQL service, check whether TimescaleDB is offered; Cirrova works either way.

| Setting | Default | Purpose |
| --- | --- | --- |
| `Cirrova__TimeSeries__MetricRetentionDays` | `180` | Days of metrics to keep (0 = forever). |
| `Cirrova__TimeSeries__LogRetentionDays` | `90` | Days of application and audit log to keep (0 = forever). |
| `Cirrova__TimeSeries__CompressAfterDays` | `7` | With TimescaleDB, compress data older than this (0 = off). |

### Email

Email is off until a transport is configured. SMTP works with any mail relay (Postfix, Amazon SES, SendGrid, Mailgun, Microsoft 365 SMTP AUTH and so on).

| Setting | Default | Purpose |
| --- | --- | --- |
| `Cirrova__Email__Smtp__Host` | — | SMTP server. Setting it turns on SMTP. |
| `Cirrova__Email__Smtp__Port` | `587` | Port. |
| `Cirrova__Email__Smtp__Username` / `Password` | — | Credentials; leave empty for an unauthenticated relay. |
| `Cirrova__Email__Smtp__Security` | `Auto` | `Auto`, `StartTls`, `SslOnConnect` or `None`. |

To send through Exchange Online with Microsoft Graph instead, set `Cirrova__Email__TenantId`, `ClientId` and `ClientSecret` for an app registration with the `Mail.Send` application permission (and `Cirrova__Email__Provider=Graph` if SMTP is also configured).

The sender address and name are set in the app, under **Organisation Settings → Email**.

### Report storage

Generated report files are kept on local disk under `/app/data/reports` in the container. Mount a volume at `/app/data` (Docker Compose does).

| Setting | Default | Purpose |
| --- | --- | --- |
| `Cirrova__Storage__LocalPath` | `data/reports` | Folder for report files, relative to the app directory. |
| `Cirrova__Storage__ConnectionString` | — | Azure Storage connection string. When set, reports go to Blob Storage instead (useful with several instances). |
| `Cirrova__Storage__ContainerName` | `cirrova-reports` | Blob container. |

### Single sign-on

See [SingleSignOn.md](SingleSignOn.md).

### Azure Key Vault (optional)

Set `KeyVaultUri` to load secrets from Key Vault as well. Name secrets with `--` for `:`, e.g. `Jwt--SigningKey`. Cirrova authenticates with `DefaultAzureCredential`; set `ManagedIdentityClientId` to use a user-assigned managed identity. Key Vault is not used when `ASPNETCORE_ENVIRONMENT` is `Development`.

## Data protection keys

ASP.NET Core data-protection keys (which encrypt TOTP secrets, sign-in cookies and antiforgery tokens) are stored in the database, in the `DataProtectionKeys` table. Back them up with the rest of the database: without them, users must re-enrol TOTP authenticators.
