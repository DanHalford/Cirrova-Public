# Cirrova (open-source, self-hosted) — Claude Instructions

## Project

ASP.NET Core 10 application (Razor Pages + Web API in one project). UI uses Razor, vanilla JS, Bootstrap, and Chart.js. Licensed Apache-2.0.

This repository is the open-source, self-hosted build of the former commercial Cirrova SaaS. Decisions that shape it:

- No licensing, plans, trials or feature gating — every feature is always available.
- No Beacon integration and no demo mode.
- One organisation per install, monitoring any number of Azure tenancies.
- PostgreSQL for relational data; TimescaleDB (in the same database) for metrics and application logs.
- Single sign-on through any generic OpenID Connect provider, configured install-wide.
- Azure-only services (Key Vault, Blob Storage, Microsoft Graph mail) are optional providers, never hard requirements.
- No data is migrated from the old platform; installs start fresh.

Never commit secrets. `appsettings.Development.json` is git-ignored; `appsettings.Development.example.json` shows its shape.

## Pending tasks

Tasks are tracked in [`src/Cirrova.Api/TODO.md`](src/Cirrova.Api/TODO.md), including the phased self-hosted conversion plan.

At the start of each conversation, read that file to stay aware of outstanding work. When asked to work on TODOs, implement them and remove (or tick) them as they are completed. You may add TODOs for work you identify that isn't tracked.

## Standing checks

The **Standing checks** section at the top of `TODO.md` holds recurring rules rather than pending work. Apply whichever checks a change triggers and never tick them off.

The one currently recorded is a route authorisation check: any change that adds, moves, or alters an API route must be reviewed for access scoping before it is done.

## Database migrations

Do not create migration files or update the model snapshot yourself. After making model changes, say that a migration is required and the maintainer will generate it and update the database.
