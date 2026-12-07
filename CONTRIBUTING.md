# Contributing to Cirrova

Thanks for your interest in improving Cirrova. Bug reports, feature requests and pull requests are all welcome.

## Reporting issues

- Search existing issues before opening a new one.
- Include the Cirrova version or commit, how you are hosting it, and steps to reproduce.
- **Do not report security vulnerabilities in public issues** — follow [SECURITY.md](SECURITY.md) instead.

## Development setup

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Docker.
2. Start a local database: `docker compose up -d db` (set `POSTGRES_PASSWORD=cirrova` in `.env` to match the example settings).
3. Copy `src/Cirrova.Api/appsettings.Development.example.json` to `src/Cirrova.Api/appsettings.Development.json` and fill in local values. (Or leave the connection string out to go through the first-run wizard; it saves to `data/cirrova.json` under the build output folder.)
4. Build and test:

   ```shell
   dotnet build Cirrova.slnx
   dotnet test Cirrova.slnx
   ```

   The tests in `tests/Cirrova.IntegrationTests` start a PostgreSQL + TimescaleDB container with Testcontainers. They are skipped unless `CIRROVA_INTEGRATION_TESTS=1` is set (CI always sets it):

   ```shell
   CIRROVA_INTEGRATION_TESTS=1 dotnet test Cirrova.slnx
   ```

## Pull requests

- Keep each pull request focused on one change, and explain the problem it solves.
- Add or update tests where practical.
- Make sure `dotnet build` and `dotnet test` pass.
- Never commit secrets, connection strings or `appsettings.Development.json`.

### Database changes

Schema changes use EF Core migrations in `src/Cirrova.Infrastructure/Migrations`. Generate migrations with the EF Core tooling rather than writing them by hand:

```shell
dotnet ef migrations add <Name> --project src/Cirrova.Infrastructure --startup-project src/Cirrova.Api
```

### API routes and authorisation

Any change that adds, moves or alters an API route — especially one that takes an ID in the path — must check that the caller is allowed to access the record. Resolve path IDs against something scoped to the caller (the tenancies they can access, or their own user ID), never by GUID alone, and return `404 Not Found` rather than `403 Forbidden` when access is denied. See the standing checks in `src/Cirrova.Api/TODO.md`.

## Licensing of contributions

Cirrova is licensed under the [Apache License 2.0](LICENSE). Under section 5 of that licence, any contribution you intentionally submit for inclusion is licensed under the same terms, without additional conditions.
