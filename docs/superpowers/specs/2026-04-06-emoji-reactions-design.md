# Emoji Reactions Design

**Goal:** Allow users to emoji-react to posts and replies. One reaction per user per target, enforced at DB level. Allowed emojis are DB-driven with a server-side cache.

**Tech Stack:** ASP.NET Core 10, EF Core 10 + Npgsql (PostgreSQL), xUnit, NSubstitute, Microsoft.EntityFrameworkCore.InMemory (tests)

---

## Allowed Emojis

Stored in an `emojis` table and seeded in the migration. Adding or removing emojis in future requires only a data change.

| character | name | sort_order |
|---|---|---|
| 👍 | thumbs_up | 1 |
| 👎 | thumbs_down | 2 |
| ❤️ | heart | 3 |
| 😂 | laughing | 4 |
| 😮 | surprised | 5 |
| 😢 | sad | 6 |
| 🔥 | fire | 7 |
| 🎉 | party | 8 |
| 👀 | eyes | 9 |
| 💯 | hundred | 10 |
| 🤔 | confused | 11 |
| 😭 | crying | 12 |

---

## Data Model

### `emojis` table

| Column | Type | Notes |
|---|---|---|
| `id` | SMALLINT | PK, identity |
| `character` | VARCHAR(10) | emoji character, unique |
| `name` | VARCHAR(50) | human-readable name |
| `sort_order` | SMALLINT | controls display order |

### `post_reactions` table

| Column | Type | Notes |
|---|---|---|
| `id` | UUID | PK, gen_random_uuid() |
| `post_id` | UUID | FK → posts, cascade delete |
| `user_id` | UUID | FK → users, cascade delete |
| `emoji_id` | SMALLINT | FK → emojis |
| `created_at` | TIMESTAMPTZ | default now() |

**Unique constraint:** `(user_id, post_id)` — one reaction per user per post, enforced at DB level.

### `reply_reactions` table

Identical shape to `post_reactions` with `reply_id` (FK → replies, cascade delete) instead of `post_id`.

**Unique constraint:** `(user_id, reply_id)` — one reaction per user per reply, enforced at DB level.

---

## Entities

| Action | File |
|---|---|
| Create | `Database/Entities/Emoji.cs` |
| Create | `Database/Entities/PostReaction.cs` |
| Create | `Database/Entities/ReplyReaction.cs` |
| Modify | `Database/AppDbContext.cs` |
| Create | `Database/Migrations/<timestamp>_AddReactions.cs` |

---

## Service Layer

### View model types

```csharp
record ReactionGroup(short EmojiId, string Character, string Name, int Count);
record ReactionSummary(IReadOnlyList<ReactionGroup> Groups, short? CurrentUserEmojiId);
```

Groups are ordered by `sort_order`. Only emojis with at least one reaction appear in `Groups`. `CurrentUserEmojiId` is null for unauthenticated users or users who haven't reacted.

### `IReactionService`

```csharp
Task<ReactionResult> ReactAsync(Guid userId, Guid targetId, string targetType, short emojiId);
Task<ReactionSummary> GetPostReactionsAsync(Guid postId, Guid? currentUserId);
Task<Dictionary<Guid, ReactionSummary>> GetReplyReactionsAsync(IEnumerable<Guid> replyIds, Guid? currentUserId);
```

`targetType` is `"post"` or `"reply"`.

### `ReactAsync` logic

1. Call `EnsureEmojisLoadedAsync()` — loads emoji IDs from DB into `HashSet<short>` on first call or if cache is older than 1 hour.
2. Validate `emojiId` is in the cached set. Return `ReactionResult.Fail` if not.
3. Look up existing reaction for `(userId, targetId)`.
4. **Same emoji** → delete the row (toggle off).
5. **Different emoji** → update `emoji_id` in place (replace).
6. **No existing reaction** → insert new row.
7. Return `ReactionResult.Ok`.

### Cache behaviour

`ReactionService` holds two private fields:
- `HashSet<short>? _allowedEmojiIds`
- `DateTime _cacheLoadedAt`

`EnsureEmojisLoadedAsync()` reloads from DB if `_allowedEmojiIds` is null or `DateTime.UtcNow - _cacheLoadedAt > TimeSpan.FromHours(1)`.

### `GetReplyReactionsAsync`

Fetches all reactions for a batch of reply IDs in a single query (`WHERE reply_id IN (...)`) to avoid N+1 on the post Show view. Returns a `Dictionary<Guid, ReactionSummary>` keyed by reply ID. Replies with no reactions get an entry with an empty `Groups` list.

---

## Controller

**`ReactionsController`** — `[Route("")]`

| Method | Route | Action | Auth |
|---|---|---|---|
| POST | `/posts/{id:guid}/reactions` | `ReactToPost` | `CreatorOrAbove` |
| POST | `/replies/{id:guid}/reactions` | `ReactToReply` | `CreatorOrAbove` |

Both actions:
1. Read `emojiId` from the form body.
2. Get `userId` from `User.FindFirst("sub")`.
3. Call `ReactAsync`.
4. On success → redirect to `/posts/{postId}`.
5. On invalid emoji → set `TempData["Error"]` and redirect back.

Both decorated with `[ValidateAntiForgeryToken]`. No `TimeoutCheckFilter` — reacting is not content creation.

`ReactToReply` fetches the reply from DB to resolve `postId` for the redirect.

---

## Views

### `_Reactions.cshtml` (shared partial)

**View model:**
```csharp
class ReactionsPartialViewModel
{
    public ReactionSummary Summary { get; set; }
    public Guid TargetId { get; set; }
    public string TargetType { get; set; } // "post" or "reply"
    public Guid PostId { get; set; }       // for redirect
}
```

**Renders two zones:**

1. **Active reactions** — one pill per emoji that has ≥1 reaction, showing `{character} {count}`. The pill for the current user's emoji is highlighted (Bootstrap `btn-primary`, others `btn-outline-secondary`). Each pill is a `<form>` posting to the relevant endpoint so clicking re-reacts or toggles off.

2. **Emoji picker** (authenticated users only) — all 12 emojis shown as small faded `<button>` elements inside individual `<form>` tags. Allows users to pick any emoji without needing to see an existing reaction pill first.

No JavaScript required — all interaction is standard form posts.

### `PostShowViewModel` additions

```csharp
public ReactionSummary PostReactions { get; set; } = new([], null);
public Dictionary<Guid, ReactionSummary> ReplyReactions { get; set; } = new();
```

### View changes

| File | Change |
|---|---|
| `Views/Post/Show.cshtml` | Render `_Reactions` partial below post body and inside each reply card |
| `Views/Post/Index.cshtml` | No change — reaction counts on listing pages are noisy and costly |

---

## Testing

### `ReactionServiceTests`

- `ReactAsync` inserts reaction when user has none
- `ReactAsync` with same emoji deletes it (toggle off)
- `ReactAsync` with different emoji replaces `emoji_id` in place
- `ReactAsync` rejects an emoji ID not in the allowed set
- Cache reloads after 1-hour expiry (`_cacheLoadedAt` set back in time)
- `GetPostReactionsAsync` returns correct grouped counts and `CurrentUserEmojiId`
- `GetReplyReactionsAsync` returns all reply summaries including replies with zero reactions

### `ReactionsControllerTests`

- Unauthenticated request redirects to login
- Valid react on post calls service and redirects to post
- Valid react on reply calls service and redirects to post
- Invalid emoji ID sets `TempData["Error"]` and redirects back

Uses InMemory EF + NSubstitute, consistent with existing test patterns.

---

## File Map

| Action | File |
|---|---|
| Create | `Database/Entities/Emoji.cs` |
| Create | `Database/Entities/PostReaction.cs` |
| Create | `Database/Entities/ReplyReaction.cs` |
| Modify | `Database/AppDbContext.cs` |
| Create | `Database/Migrations/<timestamp>_AddReactions.cs` |
| Create | `Reactions/ReactionResult.cs` |
| Create | `Reactions/ReactionGroup.cs` |
| Create | `Reactions/ReactionSummary.cs` |
| Create | `Reactions/IReactionService.cs` |
| Create | `Reactions/ReactionService.cs` |
| Create | `Controllers/ReactionsController.cs` |
| Create | `Models/Reactions/ReactionsPartialViewModel.cs` |
| Modify | `Models/Forum/PostShowViewModel.cs` |
| Modify | `Controllers/PostController.cs` |
| Create | `Views/Shared/_Reactions.cshtml` |
| Modify | `Views/Post/Show.cshtml` |
| Create | `tests/MvcForum.Tests/Reactions/ReactionServiceTests.cs` |
| Create | `tests/MvcForum.Tests/Reactions/ReactionsControllerTests.cs` |
