# Roles Design

**Date:** 2026-04-03  
**Status:** Approved  
**Scope:** Role-based authorization — Creator, Mod, Admin

---

## Overview

Add a three-tier role system to the existing passwordless JWT auth implementation. Roles are stored on the `User` entity and embedded in the JWT claim. All write actions perform an authoritative DB check; the JWT claim is used only for cheap read/UI gating.

---

## Data Model

### `users` table — new column
- `role` — enum (`creator`, `mod`, `admin`), default `creator`

### `mod_permissions` table — new table
One row per Mod or Admin. Created directly in the DB by an administrator (no in-app UI for this release).

| Column | Type | Default | Notes |
|---|---|---|---|
| `user_id` | UUID (FK → users) | — | Primary key |
| `max_timeout_hours` | int | 48 | Max duration this Mod may timeout a user |
| `max_soft_delete_hours` | int | 48 | Max duration this Mod may soft-delete content |

Admins do not require a `mod_permissions` row. `ModActionService` skips limit enforcement entirely when the actor's role is `Admin`.

### `user_timeouts` table — new table
Tracks active and historical timeouts. A user is considered timed out if any row exists where `expires_at > NOW()` and `user_id` matches.

| Column | Type | Notes |
|---|---|---|
| `id` | UUID | PK, gen_random_uuid() |
| `user_id` | UUID (FK → users) | The user being timed out |
| `issued_by_id` | UUID (FK → users) | The Mod/Admin who issued the timeout |
| `expires_at` | timestamp | When the timeout ends |
| `created_at` | timestamp | Default NOW() |

### `soft_deletes` table — future
Scoped to when post/comment entities are built. The role system exposes the mechanism but soft-delete enforcement is deferred until those entities exist.

---

## Permission Matrix

| Action | Creator | Mod | Admin |
|---|---|---|---|
| Post / comment | ✅ (if not timed out) | ✅ (if not timed out) | ✅ (if not timed out) |
| Edit own content | ✅ (if not timed out) | ✅ (if not timed out) | ✅ (if not timed out) |
| Soft-delete any post/comment | ❌ | ✅ (up to `max_soft_delete_hours`) | ✅ |
| Timeout a user | ❌ | ✅ (up to `max_timeout_hours`) | ✅ |
| Permanently delete a post/comment | ❌ | ❌ | ✅ |
| Permanently ban a user | ❌ | ❌ | ✅ |

**Rules:**
- A banned user's magic link verify returns 403 — they cannot log in at all
- A timed-out user can read but cannot create or edit anything
- Soft-deleted content is hidden from Creators; Mods and Admins see it with a "deleted" marker
- Mods cannot timeout or soft-delete other Mods or Admins (peer protection)

---

## Authorization Architecture

### JWT role claim
`JwtService.GenerateAccessToken()` gains a `role` parameter. The `role` claim is added to the JWT payload alongside existing `sub`, `email`, `iat`, `exp` claims.

Used for:
- ASP.NET Core policy enforcement on read-only or low-stakes endpoints
- Showing/hiding UI elements (e.g. mod panel)

### ASP.NET Core policies (registered in Program.cs)
| Policy | Requirement |
|---|---|
| `"CreatorOrAbove"` | Any authenticated user with a valid role |
| `"ModOrAbove"` | Role is `mod` or `admin` |
| `"AdminOnly"` | Role is `admin` |

### `TimeoutCheckFilter` — action filter
Applied to all create and edit endpoints. On every invocation:
1. Extract `sub` from JWT
2. Query `user_timeouts` for any active timeout (`expires_at > NOW()`)
3. If timed out: return 403 with `{ message, expiresAt, timeRemaining }`
4. If not timed out: continue

Applies to all roles — even Admins can be timed out (though in practice an Admin would remove their own timeout via DB).

### `ModActionService` — service wrapping all mod/admin writes
Handles: timeout user, soft-delete post/comment, permanent delete, permanent ban.

Before executing any action:
1. Re-fetch actor's `role` and `mod_permissions` from DB
2. Verify actor has sufficient role for the action
3. For duration-bounded actions (Mod timeout, Mod soft-delete): verify requested duration ≤ actor's personal limit
4. Verify peer protection: Mods cannot act on other Mods or Admins

---

## JWT & Token Flow Changes

### Token generation
`GenerateAccessToken(User user)` reads `user.Role` directly and writes it as the `"role"` claim. No signature change needed — role is already on the entity.

### User auto-creation
On first magic link verify, new users are created with `Role = Role.Creator`. No `ModPermissions` row is created — only Mods and Admins need one.

### Token refresh
Before issuing a new JWT, the refresh flow re-fetches the user's current `role` from DB. Role promotions/demotions take effect at the next token refresh. This lag is acceptable because role changes only happen via direct DB edits.

### Banned users
`AuthController.Verify` checks `User.IsBanned` (a bool column on `users`) before issuing tokens. Returns 403 if banned.

---

## New EF Core Entities

- `Role` — C# enum: `Creator = 0`, `Mod = 1`, `Admin = 2`
- `User` — gains `Role Role` and `bool IsBanned` properties
- `ModPermissions` — new entity, owned by a User
- `UserTimeout` — new entity with navigation to `User` (timed out) and `User` (issuer)

---

## Out of Scope (this release)

- In-app role promotion UI
- Soft-delete enforcement on posts/comments (no post/comment entities yet)
- OAuth / social login
- Token family revocation / theft detection
- Audit log for mod actions
