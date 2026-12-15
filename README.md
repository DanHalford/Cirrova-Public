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

## Getting started

```shell
cp .env.example .env    # set POSTGRES_PASSWORD
docker compose up -d --build
docker compose logs cirrova    # shows the setup code
```

Then open http://localhost:8467. A first-run wizard connects Cirrova to its database and saves its settings, then you create your organisation and owner account. For the bundled database keep the prefilled host `db` and user `cirrova`, and enter the `POSTGRES_PASSWORD` from `.env`: `localhost` would point at the Cirrova container itself. See [docs/SelfHosting.md](docs/SelfHosting.md) for production setup and every configuration option, and [docs/AzureAccess.md](docs/AzureAccess.md) for the Azure permissions Cirrova needs.

Cirrova needs only PostgreSQL. TimescaleDB is recommended for metrics and logs; Key Vault, Blob Storage and Microsoft Graph mail are optional.

## About this project

Cirrova was originally developed as a subscription-based SaaS platform. That model has since been discontinued, and the hosted service retired. This open-source build is self-hosted: one organisation per install, monitoring any number of Azure tenants, with every feature available and no licence enforcement.

## Building from source

Prerequisites: the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```shell
dotnet build Cirrova.slnx
dotnet test Cirrova.slnx
```

For local development, copy `src/Cirrova.Api/appsettings.Development.example.json` to `src/Cirrova.Api/appsettings.Development.json` and fill in your own values. That file is git-ignored; never commit secrets.

To set up single sign-on, see [docs/SingleSignOn.md](docs/SingleSignOn.md).

| Document | Contents |
| --- | --- |
| [docs/SelfHosting.md](docs/SelfHosting.md) | Docker Compose, production checklist, configuration reference |
| [docs/AzureAccess.md](docs/AzureAccess.md) | Roles and identities Cirrova needs in Azure |
| [docs/SingleSignOn.md](docs/SingleSignOn.md) | OpenID Connect single sign-on |

## Repository layout

| Path | Contents |
| --- | --- |
| `src/Cirrova.Api` | ASP.NET Core application: Razor Pages UI, REST API, background services |
| `src/Cirrova.Core` | Domain models, enums and interfaces |
| `src/Cirrova.Infrastructure` | Data access (EF Core), Azure collection, enrichers, alerting, reporting |
| `tests/` | xUnit unit tests, and Testcontainers integration tests against PostgreSQL + TimescaleDB |
| `docs/` | Documentation |

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). To report a security vulnerability, see [SECURITY.md](SECURITY.md).

## Independent project

Cirrova is an independently developed and maintained open-source software project.

Development and maintenance are undertaken in a personal capacity. The project is not affiliated with, sponsored by or endorsed by any current or former employer of its maintainers.

Cirrova does not offer commercial hosting, managed services, paid support, implementation or consultancy services. Community support is available through [GitHub](https://github.com/DanHalford/Cirrova-Public/issues).

Individuals, organisations and managed service providers are welcome to deploy, modify and integrate Cirrova into their own environments and commercial service offerings in accordance with the Apache License 2.0.

## Licence

Cirrova is licensed under the [Apache License 2.0](LICENSE).
