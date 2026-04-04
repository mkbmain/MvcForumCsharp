# Posts & Replies Design

**Date:** 2026-04-04  
**Status:** Approved

---

## Goal

Add posts and replies to the forum. Posts belong to a category. Replies belong to a post. Both are capped at 5000 characters enforced at the DB and controller level. All write actions respect the existing `TimeoutCheckFilter` and ban enforcement. Users may edit their own content within 30 minutes of creation.

---

## Data Model

### `Category`

| Column | Type | Constraints |
|--------|------|-------------|
| `Id` | `short` | PK, identity |
| `Name` | `varchar(100)` | not null |
| `Slug` | `varchar(100)` | not null, unique |
| `CreatedAt` | `timestamp` | not null, default `now()` |

Seeded at startup. No UI for category management in this iteration.

### `Post`

| Column | Type | Constraints |
|--------|------|-------------|
| `Id` | `uuid` | PK, default `gen_random_uuid()` |
| `CategoryId` | `short` | FK → `categories.id`, not null |
| `AuthorId` | `uuid` | FK → `users.id`, not null |
| `Title` | `varchar(150)` | not null |
| `Body` | `varchar(5000)` | not null, enforced at DB + controller |
| `LastActivityAt` | `timestamp` | not null — set to `CreatedAt` on creation, updated on each new reply |
| `CreatedAt` | `timestamp` | not null, default `now()` |

### `Reply`

| Column | Type | Constraints |
|--------|------|-------------|
| `Id` | `uuid` | PK, default `gen_random_uuid()` |
| `PostId` | `uuid` | FK → `posts.id`, not null |
| `AuthorId` | `uuid` | FK → `users.id`, not null |
| `Body` | `varchar(5000)` | not null, enforced at DB + controller |
| `CreatedAt` | `timestamp` | not null, default `now()` |

### `User` navigation additions

`User` gains two nav collections: `Posts` and `Replies`. No new columns on the `users` table.

---

## Character Limit Enforcement

- EF Core `HasMaxLength(5000)` maps to `varchar(5000)` in PostgreSQL — enforced at DB level.
- View models carry `[MaxLength(5000)]` and `[Required]` data annotations — enforced at controller level via `ModelState.IsValid`.
- Both layers must agree; neither is optional.

---

## Routes & Controllers

### `CategoryController`

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| GET | `/categories` | Public | List all categories |

### `PostController`

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| GET | `/categories/{slug}` | Public | Paginated posts, ordered by `LastActivityAt` desc |
| GET | `/categories/{slug}/posts/new` | `CreatorOrAbove` | Create post form |
| POST | `/categories/{slug}/posts` | `CreatorOrAbove` + `TimeoutCheckFilter` | Submit new post |
| GET | `/posts/{id}` | Public | View post + paginated replies |
| GET | `/posts/{id}/edit` | Authenticated | Edit form (author only) |
| POST | `/posts/{id}/edit` | Authenticated + `TimeoutCheckFilter` | Submit edit |

### `ReplyController`

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| POST | `/posts/{id}/replies` | `CreatorOrAbove` + `TimeoutCheckFilter` | Submit new reply |
| GET | `/replies/{id}/edit` | Authenticated | Edit form (author only) |
| POST | `/replies/{id}/edit` | Authenticated + `TimeoutCheckFilter` | Submit edit |

---

## Service Layer

### Shared types

```csharp
public record PostResult(bool Success, string? Error = null)
{
    public static PostResult Ok() => new(true);
    public static PostResult Fail(string error) => new(false, error);
}

public record ReplyResult(bool Success, string? Error = null)
{
    public static ReplyResult Ok() => new(true);
    public static ReplyResult Fail(string error) => new(false, error);
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}
```

### `IPostService` / `PostService`

- `CreatePostAsync(Guid authorId, short categoryId, string title, string body) → Task<PostResult>`
  - Re-fetches user from DB; returns `Fail` if `IsBanned`
  - Sets `LastActivityAt = CreatedAt`
- `EditPostAsync(Guid authorId, Guid postId, string body) → Task<PostResult>`
  - Edits body only — title is immutable after creation
  - Fails if caller is not the author
  - Fails if `UtcNow - post.CreatedAt > 30 minutes`
  - Re-fetches user from DB; returns `Fail` if `IsBanned`
- `GetPostsByCategoryAsync(short categoryId, int page, int pageSize) → Task<PagedResult<Post>>`
  - Ordered by `LastActivityAt` desc
- `GetPostAsync(Guid postId) → Task<Post?>`

### `IReplyService` / `ReplyService`

- `CreateReplyAsync(Guid authorId, Guid postId, string body) → Task<ReplyResult>`
  - Re-fetches user from DB; returns `Fail` if `IsBanned`
  - Updates `post.LastActivityAt = reply.CreatedAt`
- `EditReplyAsync(Guid authorId, Guid replyId, string body) → Task<ReplyResult>`
  - Fails if caller is not the author
  - Fails if `UtcNow - reply.CreatedAt > 30 minutes`
  - Re-fetches user from DB; returns `Fail` if `IsBanned`
- `GetRepliesByPostAsync(Guid postId, int page, int pageSize) → Task<PagedResult<Reply>>`
  - Ordered by `CreatedAt` desc

---

## Edit Window

The 30-minute edit window is enforced in the service layer:

```csharp
if (DateTime.UtcNow - post.CreatedAt > TimeSpan.FromMinutes(30))
    return PostResult.Fail("Posts cannot be edited more than 30 minutes after creation.");
```

Controllers surface this as a `400 Bad Request` with the error message shown in the view.

---

## Ban & Timeout Enforcement

- **Timeouts:** `TimeoutCheckFilter` applied on all write action endpoints (create post, create reply, edit post, edit reply). Filter performs a live DB lookup — already implemented.
- **Bans:** Services re-fetch the acting user from DB and return `Fail` if `IsBanned = true`. This is defence-in-depth: banned users cannot log in (Verify blocks them), but a user banned while holding a live JWT would otherwise have up to 6 hours of write access.

---

## Pagination

Default page size: **20**. `PagedResult<T>` carries `TotalPages`, `HasPreviousPage`, `HasNextPage` for view rendering. Page is 1-indexed. Out-of-range pages clamp to the last valid page.

---

## Seeding Categories

Categories are seeded in `Program.cs` via `app.Services` after `app.Build()`:

```csharp
using var scope = app.Services.CreateScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
if (!db.Categories.Any())
{
    db.Categories.AddRange(
        new Category { Name = "General", Slug = "general", CreatedAt = DateTime.UtcNow },
        new Category { Name = "Announcements", Slug = "announcements", CreatedAt = DateTime.UtcNow }
    );
    db.SaveChanges();
}
```

Slugs are the stable identifier used in URLs.

---

## Testing

All tests use EF Core in-memory DB. No controller tests — logic lives in services.

### `PostServiceTests`

- Creator can create a post
- Banned user cannot create a post
- Author can edit within 30 minutes
- Author cannot edit after 30 minutes
- Non-author cannot edit a post
- `GetPostsByCategoryAsync` returns correct page ordered by `LastActivityAt` desc

### `ReplyServiceTests`

- Creator can create a reply
- Banned user cannot create a reply
- Creating a reply updates `post.LastActivityAt`
- Author can edit within 30 minutes
- Author cannot edit after 30 minutes
- Non-author cannot edit a reply
- `GetRepliesByPostAsync` returns correct page ordered by `CreatedAt` desc

---

## File Map

| Action | File | Purpose |
|--------|------|---------|
| Create | `Database/Entities/Category.cs` | Category entity |
| Create | `Database/Entities/Post.cs` | Post entity |
| Create | `Database/Entities/Reply.cs` | Reply entity |
| Modify | `Database/Entities/User.cs` | Add Posts + Replies nav collections |
| Modify | `Database/AppDbContext.cs` | Add DbSets + model config for Category, Post, Reply |
| Create | `Database/Migrations/` | EF Core migration |
| Create | `Forum/PostResult.cs` | Result type for post actions |
| Create | `Forum/ReplyResult.cs` | Result type for reply actions |
| Create | `Forum/PagedResult.cs` | Generic pagination wrapper |
| Create | `Forum/IPostService.cs` | Post service interface |
| Create | `Forum/PostService.cs` | Post service implementation |
| Create | `Forum/IReplyService.cs` | Reply service interface |
| Create | `Forum/ReplyService.cs` | Reply service implementation |
| Create | `Controllers/CategoryController.cs` | Category listing |
| Create | `Controllers/PostController.cs` | Post CRUD |
| Create | `Controllers/ReplyController.cs` | Reply CRUD |
| Create | `Models/Forum/CreatePostViewModel.cs` | Create post form model |
| Create | `Models/Forum/EditPostViewModel.cs` | Edit post form model |
| Create | `Models/Forum/CreateReplyViewModel.cs` | Create reply form model |
| Create | `Models/Forum/EditReplyViewModel.cs` | Edit reply form model |
| Modify | `Program.cs` | Register services + seed categories |
| Create | `Views/Category/Index.cshtml` | Category list view |
| Create | `Views/Post/Index.cshtml` | Posts in category view |
| Create | `Views/Post/Create.cshtml` | Create post form |
| Create | `Views/Post/Show.cshtml` | Post + replies view |
| Create | `Views/Post/Edit.cshtml` | Edit post form |
| Create | `Views/Reply/Edit.cshtml` | Edit reply form |
| Create | `tests/MvcForum.Tests/Forum/PostServiceTests.cs` | Post service tests |
| Create | `tests/MvcForum.Tests/Forum/ReplyServiceTests.cs` | Reply service tests |
