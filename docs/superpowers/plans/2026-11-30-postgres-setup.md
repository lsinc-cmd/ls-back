# Local PostgreSQL Setup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Run PostgreSQL 17 locally in Docker, connect the .NET backend through `DATABASE_URL`, and create the `users` table via a versioned EF Core migration.

**Architecture:** A minimal layered solution (Domain, Application, Infrastructure.Postgres, WebAPI) where EF Core/Npgsql lives only in Infrastructure.Postgres and WebAPI composes it. Docker Compose owns the local database lifecycle and persistence volume.

**Tech Stack:** .NET 10, ASP.NET Core, EF Core 10.0.15, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4, PostgreSQL 17, Docker Compose, xUnit.

**Spec:** `docs/superpowers/specs/2026-11-30-postgres-setup-design.md`

## Global Constraints

- Target framework: `net10.0`; EF Core packages `10.0.15`; Npgsql provider `10.0.4`; `dotnet-ef` tool `10.0.15`.
- PostgreSQL image: `postgres:17-alpine` (never `latest`).
- Only `users` is created; no verification-code or refresh-token tables.
- No credentials in source: `DATABASE_URL` comes from environment/.env; only `.env.example` with illustrative values is committed.
- Domain must not reference EF Core, Npgsql or ASP.NET Core.
- No credentials or fallback connection strings in source: `DATABASE_URL` is required at runtime and at design time; unset means a clear failure, never a default host/user/password.
- Table/column names exactly: `users(id, name, email, password_hash, email_verified_at, created_at, updated_at)`.
- Volume name: `lsback_postgres_data`.

## Review Focus

- `DATABASE_URL` missing or malformed must fail at startup with a clear `InvalidOperationException`, not an opaque Npgsql error.
- Percent-encoded credentials (`@`, `:`, `%`) in a `postgres://` URL must decode correctly.
- A second row with the same `email` must be rejected by the database unique constraint.
- Re-running `dotnet ef database update` on an already-migrated database must be a no-op.
- `password_hash` and `name` must reject null at the database level.

---

### Task 1: Scaffold the layered solution

**Files:**
- Create: `LsBack.sln`
- Create: `src/Domain/LsBack.Domain.csproj`
- Create: `src/Application/LsBack.Application.csproj`
- Create: `src/Infrastructure.Postgres/LsBack.Infrastructure.Postgres.csproj`
- Create: `src/WebAPI/LsBack.WebAPI.csproj`
- Create: `tests/UnitTests/LsBack.UnitTests.csproj`
- Create: `.gitignore`

**Interfaces:**
- Consumes: nothing.
- Produces: assemblies `LsBack.Domain`, `LsBack.Application`, `LsBack.Infrastructure.Postgres`, `LsBack.WebAPI`, `LsBack.UnitTests`; reference graph Domain ← Application ← Infrastructure.Postgres ← WebAPI, and UnitTests → Infrastructure.Postgres.

- [ ] **Step 1: Create projects and solution**

Run:
```bash
dotnet new sln -n LsBack
dotnet new classlib -n LsBack.Domain -o src/Domain
dotnet new classlib -n LsBack.Application -o src/Application
dotnet new classlib -n LsBack.Infrastructure.Postgres -o src/Infrastructure.Postgres
dotnet new webapi -n LsBack.WebAPI -o src/WebAPI
dotnet new xunit -n LsBack.UnitTests -o tests/UnitTests
dotnet sln add src/Domain src/Application src/Infrastructure.Postgres src/WebAPI tests/UnitTests
```
Delete the template `Class1.cs` files in the class libraries and the template `WeatherForecast`-related code in `src/WebAPI/Program.cs`.

- [ ] **Step 2: Wire references and packages**

Run:
```bash
dotnet add src/Application reference src/Domain
dotnet add src/Infrastructure.Postgres reference src/Application
dotnet add src/WebAPI reference src/Infrastructure.Postgres
dotnet add tests/UnitTests reference src/Infrastructure.Postgres
dotnet add src/Infrastructure.Postgres package Npgsql.EntityFrameworkCore.PostgreSQL --version 10.0.4
dotnet add src/Infrastructure.Postgres package Microsoft.EntityFrameworkCore.Design --version 10.0.15
dotnet add tests/UnitTests package Microsoft.EntityFrameworkCore --version 10.0.15
dotnet new tool-manifest
dotnet tool install dotnet-ef --version 10.0.15
```

- [ ] **Step 3: Add `.gitignore`**

Include the standard .NET output folders (`bin/`, `obj/`), `.env`, `*.user`, `.vs/`, and IDE folders. Do not ignore `.env.example`.

- [ ] **Step 4: Verify the solution builds**

Run: `dotnet build`
Expected: `Build succeeded` with 0 errors.

- [ ] **Step 5: Commit**

```bash
git add LsBack.sln .gitignore src tests .config
git commit -m "chore: scaffold layered .NET solution"
```

---

### Task 2: Local PostgreSQL service

**Files:**
- Create: `docker-compose.yaml`
- Create: `.env.example`
- Create: `.env` (local only, gitignored)

**Interfaces:**
- Consumes: nothing.
- Produces: PostgreSQL reachable at `localhost:5432` with database/user/password from `.env`; named volume `lsback_postgres_data`.

- [ ] **Step 1: Write `docker-compose.yaml`**

```yaml
services:
  postgres:
    image: postgres:17-alpine
    container_name: lsback-postgres
    restart: unless-stopped
    environment:
      POSTGRES_DB: ${POSTGRES_DB}
      POSTGRES_USER: ${POSTGRES_USER}
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}
    ports:
      - "${POSTGRES_PORT:-5432}:5432"
    volumes:
      - lsback_postgres_data:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U $${POSTGRES_USER} -d $${POSTGRES_DB}"]
      interval: 5s
      timeout: 5s
      retries: 10
      start_period: 10s

volumes:
  lsback_postgres_data:
```

- [ ] **Step 2: Write `.env.example`**

```dotenv
POSTGRES_DB=lsback
POSTGRES_USER=lsback
POSTGRES_PASSWORD=local_dev_password
POSTGRES_PORT=5432
DATABASE_URL=postgres://lsback:local_dev_password@localhost:5432/lsback
```

- [ ] **Step 3: Create the local `.env` and start the database**

Run:
```bash
Copy-Item .env.example .env
docker compose up -d --wait
docker compose ps
```
Expected: the `postgres` service reports `healthy` and `docker compose up --wait` exits 0.

- [ ] **Step 4: Verify persistence across a restart**

Run:
```bash
docker compose restart
docker compose up -d --wait
```
Expected: service becomes healthy again and the named volume still exists (`docker volume ls` shows `lsback_postgres_data`).

- [ ] **Step 5: Commit**

```bash
git add docker-compose.yaml .env.example
git commit -m "chore: add local PostgreSQL compose service"
```

---

### Task 3: `User` entity and `Application` placeholder

**Files:**
- Create: `src/Domain/Users/User.cs`
- Delete: `src/Application/Class1.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `LsBack.Domain.Users.User` with `Guid Id`, `string Name`, `string Email`, `string PasswordHash`, `DateTimeOffset? EmailVerifiedAt`, `DateTimeOffset CreatedAt`, `DateTimeOffset UpdatedAt`; all properties have private setters and a private parameterless constructor for EF.

- [ ] **Step 1: Write `User`**

Properties as listed in Interfaces. Use `DateTimeOffset` (maps to `timestamptz`). No EF attributes, no public constructor; behavior arrives with the auth task.

- [ ] **Step 2: Verify build**

Run: `dotnet build src/Domain`
Expected: success.

- [ ] **Step 3: Commit**

```bash
git add src/Domain src/Application
git commit -m "feat: add User entity"
```

---

### Task 4: EF Core model and `users` mapping

**Files:**
- Create: `src/Infrastructure.Postgres/Persistence/AppDbContext.cs`
- Create: `src/Infrastructure.Postgres/Persistence/UserConfiguration.cs`
- Create: `src/Infrastructure.Postgres/Persistence/AppDbContextFactory.cs`
- Test: `tests/UnitTests/Persistence/UserModelTests.cs`

**Interfaces:**
- Consumes: `LsBack.Domain.Users.User`.
- Produces: `AppDbContext(DbContextOptions<AppDbContext>)` with `DbSet<User> Users`; design-time factory `AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>`.

- [ ] **Step 1: Write the failing mapping tests**

`tests/UnitTests/Persistence/UserModelTests.cs` asserts, using `db.Model.FindEntityType(typeof(User))` with an Npgsql-only `DbContextOptionsBuilder` (no connection opened):
- entity maps to table `users`;
- property column names are `id`, `name`, `email`, `password_hash`, `email_verified_at`, `created_at`, `updated_at`;
- `email` has unique index `ux_users_email`;
- `name`, `email`, `password_hash`, `created_at`, `updated_at` are required;
- `id` has default SQL `gen_random_uuid()`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/UnitTests --filter UserModelTests`
Expected: FAIL because `AppDbContext` does not exist.

- [ ] **Step 3: Implement context, configuration and design-time factory**

`AppDbContext` applies all `IEntityTypeConfiguration<>` from its assembly. `UserConfiguration` implements the exact table/columns, lengths from the spec (`name` 200, `email` 320, `password_hash` 255), the unique index, and `now()` defaults for timestamps. `AppDbContextFactory` reads `DATABASE_URL` from the environment and throws `InvalidOperationException` naming it when unset — no fallback credentials anywhere in source — then calls `DatabaseUrlParser.Parse` and `UseNpgsql` (the parser is added in Task 5; until then, use the raw value).

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/UnitTests --filter UserModelTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/Infrastructure.Postgres tests/UnitTests
git commit -m "feat: map users table with EF Core"
```

---

### Task 5: `DATABASE_URL` parsing and DI wiring

**Files:**
- Create: `src/Infrastructure.Postgres/Configuration/DatabaseUrlParser.cs`
- Create: `src/Infrastructure.Postgres/Configuration/PostgresServiceCollectionExtensions.cs`
- Test: `tests/UnitTests/Configuration/DatabaseUrlParserTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`.
- Produces: `public static string DatabaseUrlParser.Parse(string databaseUrl)`; `public static IServiceCollection AddPostgres(this IServiceCollection services, IConfiguration configuration)`.

- [ ] **Step 1: Write the failing parser tests**

Cases:
- `postgres://user:pass@localhost:5432/db` → `Host=localhost;Port=5432;Database=db;Username=user;Password=pass`.
- `postgresql://user:p%40ss%3Aword@db.example.com:6543/app?sslmode=require` → decoded password `p@ss:word`, `Ssl Mode=Require`.
- A key/value string like `Host=localhost;Database=db;Username=u;Password=p` passes through unchanged.
- Empty/whitespace input throws `ArgumentException`.
- `AddPostgres` throws `InvalidOperationException` mentioning `DATABASE_URL` when configuration lacks it.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/UnitTests --filter DatabaseUrlParserTests`
Expected: FAIL because the parser does not exist.

- [ ] **Step 3: Implement parser and DI extension**

`Parse` detects an absolute `postgres`/`postgresql` URI; otherwise returns the input. Build an `NpgsqlConnectionStringBuilder` from host, port (default 5432), path as database, and URL-decoded user info. Apply the `sslmode` query value to `SslMode` via `Enum.Parse<SslMode>(value, ignoreCase: true)`; ignore unknown query keys. `AddPostgres` reads `configuration["DATABASE_URL"]`, throws `InvalidOperationException("DATABASE_URL is not configured.")` when missing, and registers `AddDbContext<AppDbContext>` with `UseNpgsql` and the migrations assembly set to the Infrastructure.Postgres assembly.

- [ ] **Step 4: Run all unit tests**

Run: `dotnet test`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/Infrastructure.Postgres tests/UnitTests
git commit -m "feat: configure PostgreSQL from DATABASE_URL"
```

---

### Task 6: Initial migration and WebAPI health endpoint

**Files:**
- Create: `src/Infrastructure.Postgres/Migrations/*_InitialCreate.cs` (generated)
- Modify: `src/WebAPI/Program.cs`
- Modify: `src/WebAPI/appsettings.json` (remove template logging noise only if needed)

**Interfaces:**
- Consumes: `AddPostgres`, `AppDbContext`.
- Produces: `GET /health/db` → `200 {"status":"healthy"}` when a connection opens, `503` otherwise; migration `InitialCreate`.

- [ ] **Step 1: Generate the migration**

Run: `dotnet ef migrations add InitialCreate --project src/Infrastructure.Postgres --startup-project src/WebAPI --output-dir Migrations`
Expected: generated migration contains `CreateTable("users", ...)`, `gen_random_uuid()` default, unique index `ux_users_email`.

- [ ] **Step 2: Implement `Program.cs`**

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddPostgres(builder.Configuration);

var app = builder.Build();

app.MapGet("/health/db", async (AppDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "healthy" })
        : Results.Json(new { status = "unhealthy" }, statusCode: 503));

app.Run();
```
Keep the default `appsettings.json`; no secrets in it.

- [ ] **Step 3: Apply the migration to the empty database**

Run:
```bash
dotnet ef database update --project src/Infrastructure.Postgres --startup-project src/WebAPI
docker exec lsback-postgres psql -U lsback -d lsback -c "\d users"
```
Expected: table `users` with all seven columns, PK, unique index.

- [ ] **Step 4: Verify the endpoint**

Run in one terminal: `dotnet run --project src/WebAPI`; in another: `curl http://localhost:5000/health/db` (use the port printed by ASP.NET Core).
Expected: `200` with `{"status":"healthy"}`.

- [ ] **Step 5: Commit**

```bash
git add src/Infrastructure.Postgres/Migrations src/WebAPI
git commit -m "feat: create users migration and database health check"
```

---

### Task 7: Documentation and end-to-end verification

**Files:**
- Create/Modify: `README.md`

**Interfaces:**
- Consumes: all prior tasks.
- Produces: documented commands for start, readiness, stop, migrate, recreate schema, and destructive volume removal.

- [ ] **Step 1: Write `README.md`**

Cover prerequisites (.NET 10 SDK, Docker), `Copy-Item .env.example .env`, `docker compose up -d --wait`, `docker compose ps`, `docker compose stop`/`down`, `dotnet tool restore`, `dotnet ef database update`, recreating the schema (`dotnet ef database drop --force` + `database update`), running tests, the `/health/db` endpoint, and a warning that `docker compose down -v` deletes persisted local data.

- [ ] **Step 2: Run the full verification from a clean state**

Run:
```bash
docker compose down -v
docker compose up -d --wait
dotnet tool restore
dotnet build
dotnet test
dotnet ef database update --project src/Infrastructure.Postgres --startup-project src/WebAPI
docker exec lsback-postgres psql -U lsback -d lsback -c "INSERT INTO users (name, email, password_hash) VALUES ('Test', 'test@example.com', 'hash');"
docker exec lsback-postgres psql -U lsback -d lsback -c "INSERT INTO users (name, email, password_hash) VALUES ('Test', 'test@example.com', 'hash');"
```
Expected: build/tests pass; both inserts succeed (first) and the second fails with a unique violation on `ux_users_email`.

- [ ] **Step 3: Verify duplicates and re-applying migrations**

Run:
```bash
dotnet ef database update --project src/Infrastructure.Postgres --startup-project src/WebAPI
```
Expected: exit 0, "No migrations were applied" (idempotent).

- [ ] **Step 4: Commit**

```bash
git add README.md
git commit -m "docs: document local database workflow"
```
