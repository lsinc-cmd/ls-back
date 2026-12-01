# LsBack

Backend for the LsBack mobile application. It is a modular monolith built with .NET 10 and PostgreSQL 17, organized in the layers described in [AGENTS.md](AGENTS.md).

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`dotnet --version` should report `10.x`).
- [Docker](https://www.docker.com/products/docker-desktop/) with Docker Compose v2 (`docker compose version`).
- PowerShell or a bash-compatible shell.

## First-time setup

1. Create your local environment file from the template:

   PowerShell:

   ```powershell
   Copy-Item .env.example .env
   ```

   bash:

   ```bash
   cp .env.example .env
   ```

   `.env` is gitignored. Never commit real credentials; `.env.example` must stay free of secrets.

2. Keep `POSTGRES_PORT` in sync with the port inside `DATABASE_URL`. Compose reads `.env`, but it cannot interpolate a value from inside another value, so `DATABASE_URL` is used exactly as written by the application. If you change one port, change both.

3. Restore the local .NET tools (EF Core CLI):

   ```bash
   dotnet tool restore
   ```

4. Start PostgreSQL and wait until it is healthy:

   ```bash
   docker compose up -d --wait
   ```

   The first run pulls the `postgres:17-alpine` image and creates the `lsback_postgres_data` volume.

5. Confirm readiness:

   ```bash
   docker compose ps
   ```

   The `lsback-postgres` container should report `(healthy)`. `docker compose up -d --wait` already blocks until the healthcheck passes.

## Loading `DATABASE_URL`

Both EF Core commands and the WebAPI read `DATABASE_URL` from environment variables. Neither reads `.env` automatically, so load it into your shell before running them.

PowerShell:

```powershell
$env:DATABASE_URL = (Get-Content .env | Where-Object { $_ -match '^DATABASE_URL=' }) -replace '^DATABASE_URL=', ''
```

bash:

```bash
export DATABASE_URL="$(sed -n 's/^DATABASE_URL=//p' .env)"
```

The same shell must be used for the command that needs the value. If `DATABASE_URL` is missing, EF Core fails with an explicit "DATABASE_URL is not configured" error.

## Database schema and migrations

Apply the migrations:

```bash
dotnet ef database update --project src/Infrastructure.Postgres --startup-project src/WebAPI
```

Re-running the command is safe and idempotent. When the database is current it reports that no migrations were applied.

### `users` table

The `InitialCreate` migration creates the `users` table:

| Column | Type | Constraints |
| --- | --- | --- |
| `id` | `uuid` | Primary key, default `gen_random_uuid()` |
| `name` | `character varying(200)` | Not null |
| `email` | `character varying(320)` | Not null, unique index `ux_users_email` |
| `password_hash` | `character varying(255)` | Not null |
| `email_verified_at` | `timestamp with time zone` | Nullable |
| `created_at` | `timestamp with time zone` | Not null, default `now()` |
| `updated_at` | `timestamp with time zone` | Not null, default `now()` |

Inserting a duplicate email fails with PostgreSQL error `23505` (unique violation) on `ux_users_email`.

### Drop and recreate the database

To drop the whole `lsback` database and recreate it from migrations while keeping the PostgreSQL container and its volume:

```bash
dotnet ef database drop --force --project src/Infrastructure.Postgres --startup-project src/WebAPI
dotnet ef database update --project src/Infrastructure.Postgres --startup-project src/WebAPI
```

`--force` skips the confirmation prompt. This drops the entire database and destroys all of its data, then `database update` rebuilds it from migrations.

## Build and tests

```bash
dotnet build
dotnet test
```

## Run the API

With `DATABASE_URL` loaded in the current shell:

```bash
dotnet run --project src/WebAPI --urls http://127.0.0.1:5080
```

Check database connectivity from another terminal:

PowerShell:

```powershell
Invoke-RestMethod http://127.0.0.1:5080/health/db
```

bash:

```bash
curl -i http://127.0.0.1:5080/health/db
```

A healthy database returns HTTP `200` with `{"status":"healthy"}`. If the database is unreachable the endpoint returns HTTP `503` with `{"status":"unhealthy"}`.

## Stop, restart, and clean up

Stop the container but keep its data:

```bash
docker compose stop
```

Start it again after `docker compose stop`:

```bash
docker compose start
```

Check readiness with `docker compose ps`; wait until the container reports `(healthy)`. Alternatively, `docker compose up -d --wait` also starts the service and blocks until the healthcheck passes.

Restart the running container:

```bash
docker compose restart
```

Remove the container and network but keep the named volume and its data:

```bash
docker compose down
```

> `docker compose down -v` removes the named volume `lsback_postgres_data` and **deletes all local database data**. Use `docker compose down` if you want to keep your data.

### Destructive reset (deletes all local data)

**This permanently deletes all data stored in the local PostgreSQL volume.**

```bash
docker compose down -v
docker compose up -d --wait
```

`docker compose down -v` removes the volume declared in `docker-compose.yaml`. If you only need to remove a leftover or stale volume, you can do it explicitly instead:

```bash
docker compose down
docker volume rm lsback_postgres_data
docker compose up -d --wait
```

Make sure no container is still using the volume before removing it (`docker ps -a --filter volume=lsback_postgres_data`). After starting, recreate the database with `dotnet ef database update` as described above.

A clone that ran an earlier version of `docker-compose.yaml` may still have a volume named `ls-back_lsback_postgres_data` (the default project-prefixed name). The current configuration does not use it, so it is safe to remove once no container references it:

```bash
docker ps -a --filter volume=ls-back_lsback_postgres_data
docker volume rm ls-back_lsback_postgres_data
```

## Project layout

```text
src/
  Domain/                  Entities and business rules
  Application/             Use cases and contracts
  Infrastructure.Postgres/ EF Core, Npgsql, migrations
  WebAPI/                  HTTP endpoints and composition
tests/
  UnitTests/               Isolated unit tests
```

## Troubleshooting

- **`DATABASE_URL is not configured`**: load `.env` into the current shell as shown above.
- **`/health/db` returns `503`**: confirm the container is healthy with `docker compose ps` and that the port in `DATABASE_URL` matches `POSTGRES_PORT`.
- **Port already in use**: change `POSTGRES_PORT` in `.env` and the matching port inside `DATABASE_URL`, then run `docker compose up -d --wait` again.
