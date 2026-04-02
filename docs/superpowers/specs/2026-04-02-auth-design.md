# Auth Design — MvcForum

**Date:** 2026-04-02
**Status:** Approved

---

## Summary

Passwordless authentication via magic links, issuing JWTs (access + refresh tokens). No OAuth providers. Designed to support both the MVC web app (JWT in HttpOnly cookie) and 3rd party frontends (JWT via Bearer header). All expiry durations are configurable via `appsettings.json`.

---

## Architecture

### Components

**`AuthController`**
Handles all auth routes: login page, magic link request, link verification, token refresh, and logout. Renders MVC views for the web app and also exposes `/api/auth/*` equivalents that return JSON for API consumers.

**`JwtService`**
Generates and validates JWTs. Reads expiry config from `AuthSettings`. Issues access tokens (default 6h) and refresh tokens (default 48h, stored in DB as UUID).

**`AuthSettings`**
Strongly-typed config class bound from the `Auth` section of `appsettings.json`:

```json
"Auth": {
  "JwtSecret": "<your-secret-key>",
  "AccessTokenExpiryHours": 6,
  "RefreshTokenExpiryHours": 48,
  "MagicLinkExpiryMinutes": 15
}
```

**`IUserLoggedIn`**
Interface called after a magic link is generated. Decouples auth from email delivery — future impls can fire an event, call an email API, etc.

```csharp
public interface IUserLoggedIn
{
    Task NotifyAsync(string email, Guid sessionId, DateTime expiry);
}
```

A `NoOpUserLoggedIn` stub is registered in DI until a real impl is provided.

**Dual-mode JWT auth**
`AddJwtBearer()` is configured with an `OnMessageReceived` hook that reads the token from the `access_token` HttpOnly cookie when no `Authorization` header is present. This makes `[Authorize]` work transparently for both MVC views and external API consumers with no separate auth scheme needed.

---

## Data Model

DB-first: tables created manually in PostgreSQL, then EF Core models scaffolded via `dotnet ef dbcontext scaffold`.

```sql
CREATE TABLE users (
    id          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email       VARCHAR(255) UNIQUE NOT NULL,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE magic_link_tokens (
    id          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id     UUID NOT NULL REFERENCES users(id),
    token       UUID NOT NULL UNIQUE,
    expires_at  TIMESTAMPTZ NOT NULL,
    used_at     TIMESTAMPTZ,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE refresh_tokens (
    id          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id     UUID NOT NULL REFERENCES users(id),
    token       UUID NOT NULL UNIQUE,
    expires_at  TIMESTAMPTZ NOT NULL,
    revoked_at  TIMESTAMPTZ,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
```

Refresh tokens rotate on every use: the old token is revoked and a new one issued alongside the new access JWT. This provides token theft detection — a reused revoked token can trigger revocation of all tokens for that user.

---

## Auth Flow

### 1. Request Magic Link

`POST /auth/login` (form submit from login page)

1. Upsert into `users` by email (create if not exists)
2. Generate `token = Guid.NewGuid()`
3. Insert into `magic_link_tokens` with `expires_at = now + MagicLinkExpiryMinutes`
4. Call `IUserLoggedIn.NotifyAsync(email, token, expiry)`
5. Render "check your email" confirmation view

### 2. Verify Magic Link

`GET /auth/verify?token=<guid>`

Single endpoint — the email always links here regardless of client type.

1. Look up token in `magic_link_tokens`: must exist, `used_at` is null, `expires_at > now`
2. Set `used_at = now`
3. Issue JWT access token (`exp = now + AccessTokenExpiryHours`)
4. Generate refresh token UUID, insert into `refresh_tokens` with `expires_at = now + RefreshTokenExpiryHours`
5. Always set JWT in HttpOnly cookie `access_token`
6. **If `Accept: text/html`** (MVC web app): redirect to `/`
7. **If `Accept: application/json`** (API consumer): return `{ access_token, refresh_token, expires_in }` — client discards cookie, uses Bearer token going forward

### 3. Refresh

`POST /auth/refresh`
Body: `{ "refresh_token": "<uuid>" }`

1. Look up token: must exist, `revoked_at` is null, `expires_at > now`
2. Set `revoked_at = now` on old token
3. Issue new JWT (6h) + new refresh token UUID (48h), store new refresh token
4. Return `{ access_token, refresh_token, expires_in }`

### 4. Logout

`POST /auth/logout` (requires valid JWT)

1. Extract `sub` (userId) from the JWT in the request
2. Set `revoked_at = now` on all active `refresh_tokens` for that user
3. Clear `access_token` cookie
4. Redirect to login page (or return `204 No Content` for API consumers)

---

## JWT Structure

- **Algorithm:** HMAC-SHA256
- **Claims:** `sub` (userId as string), `email`, `iat`, `exp`
- **Secret:** from `AuthSettings.JwtSecret` (min 32 chars recommended)

---

## Login Page

Simple single-field form: email input + submit button. After submit, replaced by a confirmation screen ("we've sent you a link — check your inbox"). No password field, no registration form — users are auto-created on first login.

---

## NuGet Packages Required

| Package | Purpose |
|---|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | JWT validation middleware |
| `Microsoft.EntityFrameworkCore` | EF Core ORM |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | PostgreSQL EF provider |
| `Microsoft.EntityFrameworkCore.Design` | EF scaffolding CLI tools |
| `System.IdentityModel.Tokens.Jwt` | JWT generation |

---

## Out of Scope

- Email delivery implementation (covered by `IUserLoggedIn` stub)
- OAuth providers (Google, Microsoft) — deferred
- Role-based authorization — deferred
- Token theft detection / full refresh token family revocation — deferred
