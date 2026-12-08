# Authentication Slice — Design

## Intent

Deliver registration, e-mail verification, sign-in and token refresh as a vertical slice over the existing layered backend, with codes and passwords stored only as hashes, no account-enumeration leaks, and concurrency safety enforced in PostgreSQL.

## Goals

- `POST /register` creates a pending account, stores a verification code, and sends it by e-mail.
- `POST /validate-email` confirms the account and returns `EMAIL_VERIFIED`.
- `POST /sign-in` returns a short-lived access JWT and a rotating refresh token.
- `POST /refresh-token` rotates the refresh token and issues a new pair.
- `POST /resend-email-validation-code` rotates the code, with cooldown and hourly caps.
- No plaintext password or verification code is ever persisted. In Development the e-mail sender logs the code so the flow can be exercised locally; outside Development it never is logged.

## Non-goals

- Choosing or integrating a production e-mail provider (port only; the provider is added later).
- Password reset, logout/revocation UI, MFA, OAuth/social login.
- Account lockout, audit dashboards, reuse-detection token families.
- E-mail templates beyond a minimal plain-text message.

## Approaches considered

1. **Vertical auth module across the existing layers, plus `Infrastructure.Security` (chosen).** Domain owns `User`, `EmailVerificationCode`, `RefreshToken`; Application owns use cases and ports; Infrastructure.Postgres owns EF mappings/repositories and the partial unique index; Infrastructure.Security owns BCrypt, JWT, HMAC and token generation; Infrastructure.Client owns e-mail; WebAPI maps endpoints. This preserves the dependency direction in `AGENTS.md` and keeps cryptographic/Framework details out of Application.
2. **Full ASP.NET Core Identity.** Rejected: it brings its own schema, token providers and UI-oriented services, which duplicates the requested flows and hides business rules the task asks us to own.
3. **One `AuthService` in Application touching `DbContext` directly.** Rejected: breaks the layer boundary and makes the concurrency rules untestable without a database.

## Decisions

| Decision | Choice |
| --- | --- |
| Password hashing | BCrypt.Net-Next, work factor 12; password at least 10 characters and at most 72 UTF-8 bytes, no forced character classes |
| Access token | JWT HS256, 15 minutes, issuer/audience validated |
| Refresh token | Opaque 32-byte random value, stored as SHA-256 hash, 30 days, rotated on every use, old token revoked |
| Verification code | 6 numeric digits, 15-minute expiry, max 5 attempts, 60-second resend cooldown, max 5 codes/hour |
| Code storage | HMAC-SHA256 with a server pepper; constant-time comparison |
| Account enumeration | `/register` and `/resend-email-validation-code` always return a generic `202`; `/sign-in` returns one generic `401` for both wrong e-mail and wrong password |
| Concurrent resend | `SELECT ... FOR UPDATE` on the `users` row + partial unique index for one active code per user |
| E-mail | `IEmailSender` port; Development logs the code, any other environment uses an explicit "not configured" sender that fails loudly |
| Local code retrieval | Read the code from the Development application log; no HTTP route |
| Timestamps | `DateTimeOffset.UtcNow` only; PostgreSQL `timestamptz` |

## Schema additions (migrations `AddAuth` and `AddAuthConstraints`)

### `email_verification_codes`

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK, default `gen_random_uuid()` |
| `user_id` | uuid | FK `users(id)` `ON DELETE CASCADE`, not null |
| `code_hash` | text | HMAC-SHA256 hex, not null |
| `status` | text | `active` / `used` / `superseded`, not null, default `active` |
| `attempts` | integer | not null, default 0 |
| `expires_at` | timestamptz | not null |
| `created_at` | timestamptz | not null, default `now()` |
| `used_at` | timestamptz | null |

Defaults and constraints:
- `status` defaults to `active`; `attempts` defaults to `0`.
- `ck_evc_status` — `CHECK (status IN ('active','used','superseded'))`.

Indexes:
- `ux_evc_one_active_per_user` — unique partial on `(user_id) WHERE status = 'active'`.
- `ix_evc_user_created` — on `(user_id, created_at)` for the hourly cap.

### `refresh_tokens`

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK, default `gen_random_uuid()` |
| `user_id` | uuid | FK `users(id)` `ON DELETE CASCADE`, not null |
| `token_hash` | text | SHA-256 hex, not null, unique |
| `expires_at` | timestamptz | not null |
| `created_at` | timestamptz | not null, default `now()` |
| `revoked_at` | timestamptz | null |
| `replaced_by_token_id` | uuid | null, rotation audit (no FK, avoids insert-ordering coupling) |

Indexes: unique on `token_hash`; `ix_refresh_tokens_user` on `(user_id)`.

`users` is unchanged; e-mail uniqueness remains `ux_users_email`, and e-mails are stored lowercased/trimmed.

## API contract

All error bodies use `{ "status": "<CODE>", "errors": { "<field>": ["..."] } }` with `errors` omitted when empty.

| Method | Route | Request | Success | Notes |
| --- | --- | --- | --- | --- |
| POST | `/register` | `{name,email,password}` | `202 {"status":"EMAIL_VERIFICATION_REQUIRED"}` | Same response for a duplicate e-mail; no second account, no e-mail sent |
| POST | `/validate-email` | `{email,code}` | `200 {"status":"EMAIL_VERIFIED"}` | Unknown, expired, used, superseded or already-verified → uniform `400 INVALID_CODE` |
| POST | `/sign-in` | `{email,password}` | `200 {accessToken,refreshToken,tokenType:"Bearer",expiresIn:900}` | `403 EMAIL_VERIFICATION_REQUIRED` when not verified; `401 INVALID_CREDENTIALS` otherwise |
| POST | `/refresh-token` | `{refreshToken}` | Same token body | Blank/missing body field → `400 VALIDATION_ERROR`; unknown/expired/revoked stored token → `401 INVALID_REFRESH_TOKEN` |
| POST | `/resend-email-validation-code` | `{email}` | `202 {"status":"CODE_SENT"}` | Generic for unknown/verified accounts; cooldown/cap applied silently |

Validation failures return `400 VALIDATION_ERROR`.

## Flows

**Register.** Normalize and validate input → hash password → open transaction → insert pending user and active code; on `ux_users_email` conflict roll back and return the generic `202` → commit → send e-mail outside the transaction. A send failure is logged and still returns `202`; the user can resend.

**Validate.** Normalize e-mail → transaction with `SELECT ... FOR UPDATE` on the user → reject uniformly with `INVALID_CODE` if the account is unknown, already verified, or has no active usable code → reject if expired/used or attempts = 5 → increment attempts → constant-time compare → on success mark code `used`, set `email_verified_at`, commit → `EMAIL_VERIFIED`. The same response for every failure means the route cannot be used to learn whether an account exists or is already verified.

**Sign in.** Normalize e-mail → load user → if absent, verify against a dummy BCrypt hash to keep timing comparable → reject invalid credentials → reject unverified e-mail → issue JWT and store a new refresh-token hash → return both.

**Resend.** Normalize e-mail → transaction, lock the user row → if no pending user, return generic `202` without side effects → check cooldown and hourly cap → supersede active codes, insert a new one → commit → send → generic `202`. Unknown accounts also consume the per-IP middleware budget.

**Refresh.** Hash the presented token → transaction, lock the row → reject missing/expired/already-revoked → mark old `revoked_at` + `replaced_by_token_id` → insert new hash → issue a new access token.

## Configuration

Bound and validated at startup; missing/blank values stop the application:

- `Jwt:Issuer`, `Jwt:Audience`, `Jwt:Secret` (≥ 32 bytes), `Jwt:AccessTokenMinutes=15`, `Jwt:RefreshTokenDays=30`
- `Verification:CodePepper` (≥ 32 bytes), `Verification:CodeLifetimeMinutes=15`, `Verification:ResendCooldownSeconds=60`, `Verification:MaxCodesPerHour=5`, `Verification:MaxAttempts=5`
- `RateLimit:ResendPerMinutePerIp=10`

Provided through environment variables (`Jwt__Secret`, `Verification__CodePepper`, …) or user-secrets; never committed. `.env.example` gains illustrative placeholders only.

## Concurrency and correctness

- Resend and validate serialize per user with `SELECT ... FOR UPDATE`.
- The partial unique index makes "one active code per user" a database invariant even if a future path forgets the lock; a `23505` is handled as a retry/generic response.
- Registration tolerates the e-mail unique race by treating `23505` on `ux_users_email` as the generic duplicate path.
- `updated_at` is set explicitly by the Application on every mutation; the database default only covers inserts.

## Testing

- **Unit:** domain invariants (code lifecycle, verification, token revocation), use cases with in-memory fakes (register/duplicate/validation errors, validate expiry/attempts/success, sign-in states, resend cooldown/cap, refresh rotation).
- **Integration (Testcontainers PostgreSQL):** EF mappings, partial index enforcement (second active insert → `23505`), row-lock serialization, repository queries.
- **Functional (`WebApplicationFactory` + Testcontainers):** the five routes end-to-end, including generic `202` for duplicate registration/resend, `403` for unverified sign-in, and refresh rotation.
- **Contract:** response shapes for the success and error envelopes above.

## Risks

- BCrypt work factor 12 adds ~250 ms per hash; sign-in and register are the only callers.
- Development logs the verification code; the sender must be registered only when `ASPNETCORE_ENVIRONMENT=Development`.
- The production e-mail sender is intentionally absent; deploying outside Development without a provider fails on first send rather than silently dropping mail.
