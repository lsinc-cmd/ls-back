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

2. Keep `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` and `POSTGRES_PORT` in sync with the matching parts of `DATABASE_URL`. The database name, user, password and port therefore appear twice: once as Compose variables and once inside `DATABASE_URL`. Compose reads `.env`, but it cannot interpolate a value from inside another value, so `DATABASE_URL` is used exactly as written by the application. If you change any of them, change both places.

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

## Authentication configuration

The authentication endpoints need JWT and verification settings in addition to `DATABASE_URL`. They are bound at startup, so the API fails fast when a required value is missing or too short.

| Environment variable | Purpose | Default |
| --- | --- | --- |
| `JWT__SECRET` | HMAC signing secret, at least 32 characters | required |
| `JWT__ISSUER` | Access-token issuer | required |
| `JWT__AUDIENCE` | Access-token audience | required |
| `JWT__ACCESSTOKENMINUTES` | Access-token lifetime | `15` |
| `JWT__REFRESHTOKENDAYS` | Refresh-token lifetime | `30` |
| `VERIFICATION__CODEPEPPER` | HMAC pepper for verification codes, at least 32 characters | required |
| `VERIFICATION__CODELIFETIMEMINUTES` | Verification-code lifetime | `15` |
| `VERIFICATION__RESENDCOOLDOWNSECONDS` | Cooldown between resends | `60` |
| `VERIFICATION__MAXCODESPERHOUR` | Verification codes issued per user per hour | `5` |
| `VERIFICATION__MAXATTEMPTS` | Failed validation attempts per code | `5` |
| `RATELIMIT__RESENDPERMINUTEPERIP` | Resend requests allowed per remote IP per minute | `10` |

Set them in the current shell. PowerShell:

```powershell
$env:JWT__SECRET = "your-local-secret-with-at-least-32-characters"
$env:JWT__ISSUER = "lsback-local"
$env:JWT__AUDIENCE = "lsback-local"
$env:VERIFICATION__CODEPEPPER = "your-local-pepper-with-at-least-32-characters"
```

bash:

```bash
export JWT__SECRET="your-local-secret-with-at-least-32-characters"
export JWT__ISSUER="lsback-local"
export JWT__AUDIENCE="lsback-local"
export VERIFICATION__CODEPEPPER="your-local-pepper-with-at-least-32-characters"
```

Alternatively, load the values from `.env` in bash with `set -a; . ./.env; set +a`. Never commit real secrets; `.env` is gitignored and `.env.example` contains placeholders only.

## Authentication routes

| Method | Route | Request | Success |
| --- | --- | --- | --- |
| POST | `/api/v1/auth/register` | `{name,email,password}` | `202 {"status":"EMAIL_VERIFICATION_REQUIRED"}` |
| POST | `/api/v1/auth/validate-email` | `{email,code}` | `200 {"status":"EMAIL_VERIFIED"}` |
| POST | `/api/v1/auth/sign-in` | `{email,password}` | `200 {accessToken,refreshToken,tokenType:"Bearer",expiresIn:900}` |
| POST | `/api/v1/auth/refresh-token` | `{refreshToken}` | `200` with a new token pair |
| POST | `/api/v1/auth/resend-email-validation-code` | `{email}` | `202 {"status":"CODE_SENT"}` |

`/api/v1/auth/register` and `/api/v1/auth/resend-email-validation-code` return the generic `202` for duplicate, unknown or already verified e-mails; malformed input returns `400`. Registration rejects a trimmed name over 200 characters, a normalized e-mail over 320 characters, and a password over 72 UTF-8 bytes with `400 VALIDATION_ERROR`, so oversized input never reaches PostgreSQL. Sign-in returns the same `401 INVALID_CREDENTIALS` for a wrong password and an unknown e-mail, so the API does not reveal which accounts exist.

All error bodies use the envelope `{ "status": "<CODE>", "errors": { "<field>": ["..."] } }`; `errors` is omitted when empty. Validation failures return `400 VALIDATION_ERROR` with field keys. Other statuses:

- `400 INVALID_CODE` for an unknown, expired, used, superseded, exhausted or already verified verification code.
- `400 VALIDATION_ERROR` (with a `refreshToken` field) when the refresh-token body field is missing or blank.
- `400 INVALID_REQUEST` for malformed or missing request bodies. An unsupported media type returns `415` with the same envelope.
- `401 INVALID_CREDENTIALS` for a failed sign-in.
- `403 EMAIL_VERIFICATION_REQUIRED` when signing in before validating the e-mail.
- `401 INVALID_REFRESH_TOKEN` for an unknown, expired or revoked stored refresh token.
- `429 TOO_MANY_REQUESTS` when the resend rate limit is exceeded; the response carries `Retry-After`.

### Development e-mail code

In Development the verification code is written to the application log instead of being sent. The line starts with `DEVELOPMENT E-MAIL`:

```text
DEVELOPMENT E-MAIL — to: user@example.test, code: 123456, expires: ...
```

Read it from the terminal running `dotnet run`. The code is never exposed over HTTP: there is no `GET /get-email-validation-code` route, and that path returns `404` in every environment. Outside Development the e-mail sender is intentionally not configured, so it fails loudly instead of silently dropping mail.

### Verification and token rules

- Codes are six digits, expire after 15 minutes and accept at most 5 failed attempts.
- Resending is silent inside the 60-second cooldown and stops after 5 codes per user per hour.
- `/api/v1/auth/resend-email-validation-code` is rate limited to 10 requests per minute per remote IP.
- Refresh tokens rotate on every use: the old token is revoked and a new access/refresh pair is returned. Reusing the old refresh token returns `401 INVALID_REFRESH_TOKEN`.


## Database schema and migrations

Apply the migrations:

```bash
dotnet ef database update --project src/Infrastructure.Postgres --startup-project src/WebAPI
```

Re-running the command is safe and idempotent. When the database is current it reports that no migrations were applied.

### Create a migration

After changing the model, add a migration and then apply it:

```bash
dotnet ef migrations add <Name> --project src/Infrastructure.Postgres --startup-project src/WebAPI --output-dir Migrations
dotnet ef database update --project src/Infrastructure.Postgres --startup-project src/WebAPI
```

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

Stop the API first: `dotnet ef database drop --force` fails while clients are still connected to the database.

## Build and tests

```bash
dotnet build
dotnet test
```

## Run the API

With `DATABASE_URL` and the authentication variables loaded in the current shell:

```bash
dotnet run --project src/WebAPI --urls http://127.0.0.1:5080
```

`--urls` makes the port deterministic. Without it, the `http` launch profile in `src/WebAPI/Properties/launchSettings.json` listens on `http://localhost:5164` instead.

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

A clone that ran an earlier version of `docker-compose.yaml` may still have a stale volume whose name starts with the checkout directory name, for example `ls-back_lsback_postgres_data`. Compose uses the checkout directory name as the default project prefix, so the real name depends on where the repository was cloned. The current configuration names the volume `lsback_postgres_data` explicitly, so the prefixed volume is unused. Find it and remove it once no container references it:

```bash
docker volume ls --filter name=lsback_postgres_data
docker ps -a --filter volume=<volume-name>
docker volume rm <volume-name>
```

Replace `<volume-name>` with the prefixed name reported by `docker volume ls`.

## Project layout

```text
src/
  Domain/                  Entities and business rules
  Application/             Use cases and contracts
  Infrastructure.Postgres/ EF Core, Npgsql, migrations
  Infrastructure.Security/ Password hashing, JWT and verification-code security
  Infrastructure.Client/   External integrations, including e-mail senders
  WebAPI/                  HTTP endpoints and composition
tests/
  UnitTests/               Isolated unit tests
  IntegrationTests/        Component tests against PostgreSQL
  FunctionalTests/         HTTP-level tests with WebApplicationFactory and PostgreSQL
```

## Troubleshooting

- **`DATABASE_URL is not configured`**: load `.env` into the current shell as shown above.
- **`DATABASE_URL is not a valid PostgreSQL connection URL`**: check `DATABASE_URL` for a malformed URI or connection string, such as a non-numeric port.
- **`/health/db` returns `503`**: confirm the container is healthy with `docker compose ps` and that the port in `DATABASE_URL` matches `POSTGRES_PORT`.
- **Port already in use**: change `POSTGRES_PORT` in `.env` and the matching port inside `DATABASE_URL`, then run `docker compose up -d --wait` again.
