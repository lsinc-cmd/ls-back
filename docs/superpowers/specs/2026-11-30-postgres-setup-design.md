# Local PostgreSQL Setup — Design

## Intent

Give the backend a reproducible local database: PostgreSQL 17 running in Docker Compose, connection supplied by environment variables, and an initial EF Core migration that creates the `users` table needed by the upcoming registration, e-mail verification and login flows.

## Goals

- Start/stop/reset the local database with documented Docker Compose commands.
- Persist data in a named Docker volume across restarts.
- Healthcheck-gated readiness.
- A minimal layered .NET 10 solution whose WebAPI can open a real connection.
- No credentials or fallback connection strings in source: an unset `DATABASE_URL` fails fast at runtime and design time.
- Versioned `users` schema created from migrations, applicable to an empty database.

## Non-goals

- Production database configuration, backups, monitoring, HA.
- Registration, verification or login use cases.
- Verification-code and refresh-token tables.
- Deciding the final ORM for all future data access beyond this foundation.

## Decisions

| Decision | Choice | Why |
| --- | --- | --- |
| Backend stack | .NET 10 / ASP.NET Core | Stated in `AGENTS.md`; SDK 10.0.x installed. |
| Data access & migrations | EF Core 10 + Npgsql 10 | Native .NET convention, design-time migrations, mapping in Infrastructure. |
| PostgreSQL version | 17 (pinned `postgres:17-alpine`) | Mature, fully supported by Npgsql. |
| Connection config | single `DATABASE_URL` | Matches task; parser accepts URI and Npgsql key/value forms. |
| Initial schema | `users` only | Explicitly out of scope in the task. |
| UUID generation | `gen_random_uuid()` default | Built into PostgreSQL 13+; no extension required. |

## Structure

```
LsBack.sln
docker-compose.yaml
.env.example          (committed, illustrative values)
.env                  (local, gitignored)
README.md
src/Domain/                        User entity only
src/Application/                   placeholder for use cases
src/Infrastructure.Postgres/       AppDbContext, UserConfiguration, parser, DI, Migrations/
src/WebAPI/                        Program.cs + /health/db
tests/UnitTests/                   parser and model tests (no live DB)
```

Dependency direction follows `AGENTS.md`: Domain ← Application ← Infrastructure.Postgres ← WebAPI.

## Schema `users`

| Column | Type | Constraints |
| --- | --- | --- |
| `id` | uuid | PK, default `gen_random_uuid()` |
| `name` | varchar(200) | not null |
| `email` | varchar(320) | not null, unique index `ux_users_email` |
| `password_hash` | varchar(255) | not null |
| `email_verified_at` | timestamptz | null |
| `created_at` | timestamptz | not null, default `now()` |
| `updated_at` | timestamptz | not null, default `now()` |

Email normalization and password hashing remain application concerns for the auth task.

## Verification

- `dotnet build` and `dotnet test` pass without a running database.
- `docker compose up -d --wait` becomes healthy.
- `dotnet ef database update` applies the migration to an empty database.
- `GET /health/db` returns 200 with the database up.
- Restarting containers preserves data; `docker compose down -v` is documented as destructive.
