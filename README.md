# Cirrova

Cirrova is a self-hosted cost management and optimisation platform for Microsoft Azure. Connect one or more Azure tenants and Cirrova collects their resources, daily costs and utilisation metrics, then helps you understand and reduce your spend.

## Features

- **Cost visibility** — daily cost collection per subscription, resource group, resource and cost centre, with 30-day estimates.
- **Resource inventory** — enriched inventory across common Azure resource types, including utilisation metrics from Azure Monitor.
- **Insights** — right-sizing, idle-resource and reservation recommendations based on observed utilisation.
- **Anomaly detection** — flags unusual cost movements, with a weekly digest email.
- **Budgets and alerts** — budgets by scope or tag, with alert rules delivered by email, Microsoft Teams, Slack or webhooks.
- **Tag policy** — required-tag policies and tag-based reporting.
- **Reports** — scheduled and on-demand reports in PDF and Excel.
- **Events** — record deployments and other changes (including from CI/CD) against a tenant to explain cost changes.
- **Public API** — API-key-authenticated REST API.
- **Security** — local accounts with TOTP and passkeys, plus single sign-on through any OpenID Connect provider.

## Project status

> **Work in progress.** This repository is being converted from the former commercial Cirrova SaaS into a self-hosted open-source build. The application now runs on PostgreSQL alone (TimescaleDB optional), but packaging and setup docs are still to come, so it is not yet ready to deploy.

Planned changes:

| Area | Change |
| --- | --- |
| Licensing | All plan, trial and licence enforcement removed — every feature is available |
| Organisation model | A single organisation per install, monitoring any number of Azure tenants |
| Database | PostgreSQL instead of Azure SQL |
| Metrics and logs | TimescaleDB (in the same PostgreSQL database) instead of Azure Data Explorer |
| Single sign-on | Generic OpenID Connect instead of multi-tenant Microsoft Entra ID |
| Azure-only services | Key Vault, Blob Storage and Microsoft Graph mail become optional; local storage and SMTP become the defaults |
| Packaging | Docker image and Docker Compose deployment |

## Building from source

Prerequisites: the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```shell
dotnet build Cirrova.slnx
dotnet test Cirrova.slnx
```

For local development, copy `src/Cirrova.Api/appsettings.Development.example.json` to `src/Cirrova.Api/appsettings.Development.json` and fill in your own values. That file is git-ignored; never commit secrets.

To set up single sign-on, see [docs/SingleSignOn.md](docs/SingleSignOn.md).

## Repository layout

| Path | Contents |
| --- | --- |
| `src/Cirrova.Api` | ASP.NET Core application: Razor Pages UI, REST API, background services |
| `src/Cirrova.Core` | Domain models, enums and interfaces |
| `src/Cirrova.Infrastructure` | Data access (EF Core), Azure collection, enrichers, alerting, reporting |
| `tests/` | xUnit test projects |
| `docs/` | Documentation |

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). To report a security vulnerability, see [SECURITY.md](SECURITY.md).

## Licence

Cirrova is licensed under the [Apache License 2.0](LICENSE).
