# Emoji Reactions Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add emoji reactions to posts and replies — one per user, DB-driven allowed set with a 1-hour in-memory cache, rendered as interactive pills on the post Show view.

**Architecture:** Two reaction tables (`post_reactions`, `reply_reactions`) each with a `(user_id, target_id)` unique constraint. A DB-seeded `emojis` table drives the allowed set. `ReactionService` caches all emojis for up to 1 hour. `ReactionsController` handles toggle/replace via plain form POSTs. A shared `_Reactions.cshtml` partial renders reactions on the post body and each reply card in `Post/Show.cshtml`.

**Tech Stack:** ASP.NET Core 10, EF Core 10 + Npgsql (PostgreSQL), xUnit, NSubstitute, Microsoft.EntityFrameworkCore.InMemory (tests)

---

## File Map

| Action | File | Purpose |
|---|---|---|
| Create | `Database/Entities/Emoji.cs` | Emoji lookup entity |
| Create | `Database/Entities/PostReaction.cs` | Reaction on a post |
| Create | `Database/Entities/ReplyReaction.cs` | Reaction on a reply |
| Modify | `Database/AppDbContext.cs` | Wire up 3 new DbSets + model config |
| Create | `Database/Migrations/<ts>_AddReactions.cs` | Schema + emoji seed data |
| Create | `Reactions/ReactionResult.cs` | Success/failure result type |
| Create | `Reactions/ReactionGroup.cs` | Per-emoji count record |
| Create | `Reactions/ReactionSummary.cs` | Grouped summary for a target |
| Create | `Reactions/IReactionService.cs` | Service interface |
| Create | `Reactions/ReactionService.cs` | Service implementation |
| Create | `Controllers/ReactionsController.cs` | POST endpoints |
| Create | `Models/Reactions/ReactionsPartialViewModel.cs` | Partial view model |
| Modify | `Models/Forum/PostShowViewModel.cs` | Add reaction summary properties |
| Modify | `Controllers/PostController.cs` | Inject + call IReactionService in Show |
| Modify | `Views/_ViewImports.cshtml` | Add Models.Reactions using |
| Create | `Views/Shared/_Reactions.cshtml` | Shared reactions partial |
| Modify | `Views/Post/Show.cshtml` | Render _Reactions partial |
| Create | `tests/MvcForum.Tests/Reactions/ReactionServiceTests.cs` | Service tests |
| Create | `tests/MvcForum.Tests/Reactions/ReactionsControllerTests.cs` | Controller tests |

---

### Task 1: Emoji, PostReaction, and ReplyReaction entities

**Files:**
- Create: `Database/Entities/Emoji.cs`
- Create: `Database/Entities/PostReaction.cs`
- Create: `Database/Entities/ReplyReaction.cs`

- [ ] **Step 1: Create Emoji entity**

`Database/Entities/Emoji.cs`:
```csharp
namespace MvcForum.Database.Entities;

public class Emoji
{
    public short Id { get; set; }

    public string Character { get; set; } = null!;

    public string Name { get; set; } = null!;

    public short SortOrder { get; set; }
}
```

- [ ] **Step 2: Create PostReaction entity**

`Database/Entities/PostReaction.cs`:
```csharp
namespace MvcForum.Database.Entities;

public class PostReaction
{
    public Guid Id { get; set; }

    public Guid PostId { get; set; }

    public Guid UserId { get; set; }

    public short EmojiId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Post Post { get; set; } = null!;

    public virtual User User { get; set; } = null!;

    public virtual Emoji Emoji { get; set; } = null!;
}
```

- [ ] **Step 3: Create ReplyReaction entity**

`Database/Entities/ReplyReaction.cs`:
```csharp
namespace MvcForum.Database.Entities;

public class ReplyReaction
{
    public Guid Id { get; set; }

    public Guid ReplyId { get; set; }

    public Guid UserId { get; set; }

    public short EmojiId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Reply Reply { get; set; } = null!;

    public virtual User User { get; set; } = null!;

    public virtual Emoji Emoji { get; set; } = null!;
}
```

- [ ] **Step 4: Verify it compiles**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Database/Entities/Emoji.cs Database/Entities/PostReaction.cs Database/Entities/ReplyReaction.cs
git commit -m "feat: add Emoji, PostReaction, ReplyReaction entities"
```

---

### Task 2: AppDbContext — wire up new entities

**Files:**
- Modify: `Database/AppDbContext.cs`

- [ ] **Step 1: Add DbSets**

Add three new `DbSet` properties after the existing `Replies` DbSet in `Database/AppDbContext.cs`:

```csharp
public virtual DbSet<Emoji> Emojis { get; set; }

public virtual DbSet<PostReaction> PostReactions { get; set; }

public virtual DbSet<ReplyReaction> ReplyReactions { get; set; }
```

- [ ] **Step 2: Configure Emoji in OnModelCreating**

Add inside `OnModelCreating`, after the Reply entity configuration and before `OnModelCreatingPartial`:

```csharp
modelBuilder.Entity<Emoji>(entity =>
{
    entity.HasKey(e => e.Id).HasName("emojis_pkey");

    entity.ToTable("emojis");

    entity.Property(e => e.Id)
        .HasColumnName("id")
        .ValueGeneratedOnAdd();
    entity.Property(e => e.Character)
        .HasMaxLength(10)
        .HasColumnName("character");
    entity.HasIndex(e => e.Character, "emojis_character_key").IsUnique();
    entity.Property(e => e.Name)
        .HasMaxLength(50)
        .HasColumnName("name");
    entity.Property(e => e.SortOrder)
        .HasColumnName("sort_order");
});

modelBuilder.Entity<PostReaction>(entity =>
{
    entity.HasKey(e => e.Id).HasName("post_reactions_pkey");

    entity.ToTable("post_reactions");

    entity.Property(e => e.Id)
        .HasDefaultValueSql("gen_random_uuid()")
        .HasColumnName("id");
    entity.Property(e => e.PostId).HasColumnName("post_id");
    entity.Property(e => e.UserId).HasColumnName("user_id");
    entity.Property(e => e.EmojiId).HasColumnName("emoji_id");
    entity.Property(e => e.CreatedAt)
        .HasDefaultValueSql("now()")
        .HasColumnName("created_at");

    entity.HasIndex(e => new { e.UserId, e.PostId }, "post_reactions_user_id_post_id_key").IsUnique();

    entity.HasOne(d => d.Post)
        .WithMany()
        .HasForeignKey(d => d.PostId)
        .OnDelete(DeleteBehavior.Cascade)
        .HasConstraintName("post_reactions_post_id_fkey");

    entity.HasOne(d => d.User)
        .WithMany()
        .HasForeignKey(d => d.UserId)
        .OnDelete(DeleteBehavior.Cascade)
        .HasConstraintName("post_reactions_user_id_fkey");

    entity.HasOne(d => d.Emoji)
        .WithMany()
        .HasForeignKey(d => d.EmojiId)
        .HasConstraintName("post_reactions_emoji_id_fkey");
});

modelBuilder.Entity<ReplyReaction>(entity =>
{
    entity.HasKey(e => e.Id).HasName("reply_reactions_pkey");

    entity.ToTable("reply_reactions");

    entity.Property(e => e.Id)
        .HasDefaultValueSql("gen_random_uuid()")
        .HasColumnName("id");
    entity.Property(e => e.ReplyId).HasColumnName("reply_id");
    entity.Property(e => e.UserId).HasColumnName("user_id");
    entity.Property(e => e.EmojiId).HasColumnName("emoji_id");
    entity.Property(e => e.CreatedAt)
        .HasDefaultValueSql("now()")
        .HasColumnName("created_at");

    entity.HasIndex(e => new { e.UserId, e.ReplyId }, "reply_reactions_user_id_reply_id_key").IsUnique();

    entity.HasOne(d => d.Reply)
        .WithMany()
        .HasForeignKey(d => d.ReplyId)
        .OnDelete(DeleteBehavior.Cascade)
        .HasConstraintName("reply_reactions_reply_id_fkey");

    entity.HasOne(d => d.User)
        .WithMany()
        .HasForeignKey(d => d.UserId)
        .OnDelete(DeleteBehavior.Cascade)
        .HasConstraintName("reply_reactions_user_id_fkey");

    entity.HasOne(d => d.Emoji)
        .WithMany()
        .HasForeignKey(d => d.EmojiId)
        .HasConstraintName("reply_reactions_emoji_id_fkey");
});
```

- [ ] **Step 3: Verify it compiles**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add Database/AppDbContext.cs
git commit -m "feat: wire Emoji, PostReaction, ReplyReaction into AppDbContext"
```

---

### Task 3: EF Core migration + emoji seed data

**Files:**
- Create: `Database/Migrations/<timestamp>_AddReactions.cs` (auto-generated, then edited)

- [ ] **Step 1: Generate the migration**

```bash
dotnet ef migrations add AddReactions
```

Expected: A new file `Database/Migrations/<timestamp>_AddReactions.cs` is created.

- [ ] **Step 2: Add emoji seed data to the migration**

Open the newly generated `Database/Migrations/<timestamp>_AddReactions.cs`. Find the `Up` method. After the `CreateTable` call for `emojis` (and before the `CreateTable` calls for `post_reactions` and `reply_reactions`), add:

```csharp
migrationBuilder.InsertData(
    table: "emojis",
    columns: new[] { "character", "name", "sort_order" },
    values: new object[,]
    {
        { "👍", "thumbs_up",    (short)1  },
        { "👎", "thumbs_down",  (short)2  },
        { "❤️", "heart",        (short)3  },
        { "😂", "laughing",     (short)4  },
        { "😮", "surprised",    (short)5  },
        { "😢", "sad",          (short)6  },
        { "🔥", "fire",         (short)7  },
        { "🎉", "party",        (short)8  },
        { "👀", "eyes",         (short)9  },
        { "💯", "hundred",      (short)10 },
        { "🤔", "confused",     (short)11 },
        { "😭", "crying",       (short)12 }
    });
```

- [ ] **Step 3: Apply the migration**

```bash
dotnet ef database update
```

Expected: Migration applied successfully. Verify in psql:

```bash
psql -U postgres -d mvforum -c "\dt" | grep -E "emoji|reaction"
```

Expected output includes `emojis`, `post_reactions`, `reply_reactions`.

```bash
psql -U postgres -d mvforum -c "SELECT id, character, name FROM emojis ORDER BY sort_order;"
```

Expected: 12 rows with the emoji characters.

- [ ] **Step 4: Commit**

```bash
git add Database/Migrations/
git commit -m "feat: add EF Core migration for reactions tables and emoji seed data"
```

---

### Task 4: ReactionResult, ReactionGroup, ReactionSummary, IReactionService

**Files:**
- Create: `Reactions/ReactionResult.cs`
- Create: `Reactions/ReactionGroup.cs`
- Create: `Reactions/ReactionSummary.cs`
- Create: `Reactions/IReactionService.cs`

- [ ] **Step 1: Create ReactionResult**

`Reactions/ReactionResult.cs`:
```csharp
namespace MvcForum.Reactions;

public record ReactionResult(bool Success, string? Error = null)
{
    public static ReactionResult Ok() => new(true);
    public static ReactionResult Fail(string error) => new(false, error);
}
```

- [ ] **Step 2: Create ReactionGroup**

`Reactions/ReactionGroup.cs`:
```csharp
namespace MvcForum.Reactions;

public record ReactionGroup(short EmojiId, string Character, string Name, int Count);
```

- [ ] **Step 3: Create ReactionSummary**

`Reactions/ReactionSummary.cs`:
```csharp
namespace MvcForum.Reactions;

public record ReactionSummary(IReadOnlyList<ReactionGroup> Groups, short? CurrentUserEmojiId)
{
    public static ReactionSummary Empty => new([], null);
}
```

- [ ] **Step 4: Create IReactionService**

`Reactions/IReactionService.cs`:
```csharp
namespace MvcForum.Reactions;

public interface IReactionService
{
    Task<ReactionResult> ReactAsync(Guid userId, Guid targetId, string targetType, short emojiId);
    Task<ReactionSummary> GetPostReactionsAsync(Guid postId, Guid? currentUserId);
    Task<Dictionary<Guid, ReactionSummary>> GetReplyReactionsAsync(IEnumerable<Guid> replyIds, Guid? currentUserId);
}
```

`targetType` is `"post"` or `"reply"`.

- [ ] **Step 5: Verify it compiles**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 6: Commit**

```bash
git add Reactions/
git commit -m "feat: add ReactionResult, ReactionGroup, ReactionSummary, IReactionService"
```

---

### Task 5: ReactionService — ReactAsync (TDD)

**Files:**
- Create: `tests/MvcForum.Tests/Reactions/ReactionServiceTests.cs` (test file, built incrementally across Tasks 5 and 6)
- Create: `Reactions/ReactionService.cs`

- [ ] **Step 1: Write failing tests for ReactAsync**

Create `tests/MvcForum.Tests/Reactions/ReactionServiceTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using MvcForum.Database;
using MvcForum.Database.Entities;
using MvcForum.Reactions;

namespace MvcForum.Tests.Reactions;

public class ReactionServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ReactionService _service;

    public ReactionServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _service = new ReactionService(_db);
    }

    public void Dispose() => _db.Dispose();

    // ── helpers ──────────────────────────────────────────────────────────────

    private async Task<Emoji> AddEmojiAsync(short id, string character, string name, short sortOrder)
    {
        var emoji = new Emoji { Id = id, Character = character, Name = name, SortOrder = sortOrder };
        _db.Emojis.Add(emoji);
        await _db.SaveChangesAsync();
        return emoji;
    }

    private async Task<User> AddUserAsync()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{Guid.NewGuid()}@test.com",
            Role = Role.Creator,
            IsBanned = false,
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }

    private async Task<Post> AddPostAsync(Guid authorId)
    {
        var category = new Category { Name = "General", Slug = "general", CreatedAt = DateTime.UtcNow };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var post = new Post
        {
            Id = Guid.NewGuid(),
            CategoryId = category.Id,
            AuthorId = authorId,
            Title = "Test Post",
            Body = "Body",
            LastActivityAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();
        return post;
    }

    private async Task<Reply> AddReplyAsync(Guid postId, Guid authorId)
    {
        var reply = new Reply
        {
            Id = Guid.NewGuid(),
            PostId = postId,
            AuthorId = authorId,
            Body = "Reply body",
            CreatedAt = DateTime.UtcNow
        };
        _db.Replies.Add(reply);
        await _db.SaveChangesAsync();
        return reply;
    }

    // ── ReactAsync ────────────────────────────────────────────────────────────

    [Fact]
    public async Task ReactAsync_Post_NoExistingReaction_InsertsReaction()
    {
        var emoji = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);

        var result = await _service.ReactAsync(user.Id, post.Id, "post", emoji.Id);

        Assert.True(result.Success);
        Assert.Equal(1, await _db.PostReactions.CountAsync());
        var reaction = await _db.PostReactions.FirstAsync();
        Assert.Equal(user.Id, reaction.UserId);
        Assert.Equal(post.Id, reaction.PostId);
        Assert.Equal(emoji.Id, reaction.EmojiId);
    }

    [Fact]
    public async Task ReactAsync_Post_SameEmoji_TogglesOff()
    {
        var emoji = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        _db.PostReactions.Add(new PostReaction
        {
            Id = Guid.NewGuid(), PostId = post.Id, UserId = user.Id,
            EmojiId = emoji.Id, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _service.ReactAsync(user.Id, post.Id, "post", emoji.Id);

        Assert.True(result.Success);
        Assert.Equal(0, await _db.PostReactions.CountAsync());
    }

    [Fact]
    public async Task ReactAsync_Post_DifferentEmoji_ReplacesReaction()
    {
        var emoji1 = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
        var emoji2 = await AddEmojiAsync(2, "❤️", "heart", 2);
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        _db.PostReactions.Add(new PostReaction
        {
            Id = Guid.NewGuid(), PostId = post.Id, UserId = user.Id,
            EmojiId = emoji1.Id, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _service.ReactAsync(user.Id, post.Id, "post", emoji2.Id);

        Assert.True(result.Success);
        Assert.Equal(1, await _db.PostReactions.CountAsync());
        var reaction = await _db.PostReactions.FirstAsync();
        Assert.Equal(emoji2.Id, reaction.EmojiId);
    }

    [Fact]
    public async Task ReactAsync_InvalidEmojiId_Fails()
    {
        await AddEmojiAsync(1, "👍", "thumbs_up", 1);
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);

        var result = await _service.ReactAsync(user.Id, post.Id, "post", 99);

        Assert.False(result.Success);
        Assert.Equal(0, await _db.PostReactions.CountAsync());
    }

    [Fact]
    public async Task ReactAsync_Reply_NoExistingReaction_InsertsReaction()
    {
        var emoji = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        var reply = await AddReplyAsync(post.Id, user.Id);

        var result = await _service.ReactAsync(user.Id, reply.Id, "reply", emoji.Id);

        Assert.True(result.Success);
        Assert.Equal(1, await _db.ReplyReactions.CountAsync());
        var reaction = await _db.ReplyReactions.FirstAsync();
        Assert.Equal(reply.Id, reaction.ReplyId);
        Assert.Equal(emoji.Id, reaction.EmojiId);
    }

    [Fact]
    public async Task ReactAsync_Reply_SameEmoji_TogglesOff()
    {
        var emoji = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        var reply = await AddReplyAsync(post.Id, user.Id);
        _db.ReplyReactions.Add(new ReplyReaction
        {
            Id = Guid.NewGuid(), ReplyId = reply.Id, UserId = user.Id,
            EmojiId = emoji.Id, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _service.ReactAsync(user.Id, reply.Id, "reply", emoji.Id);

        Assert.True(result.Success);
        Assert.Equal(0, await _db.ReplyReactions.CountAsync());
    }

    [Fact]
    public async Task ReactAsync_Reply_DifferentEmoji_ReplacesReaction()
    {
        var emoji1 = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
        var emoji2 = await AddEmojiAsync(2, "❤️", "heart", 2);
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        var reply = await AddReplyAsync(post.Id, user.Id);
        _db.ReplyReactions.Add(new ReplyReaction
        {
            Id = Guid.NewGuid(), ReplyId = reply.Id, UserId = user.Id,
            EmojiId = emoji1.Id, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _service.ReactAsync(user.Id, reply.Id, "reply", emoji2.Id);

        Assert.True(result.Success);
        Assert.Equal(1, await _db.ReplyReactions.CountAsync());
        var reaction = await _db.ReplyReactions.FirstAsync();
        Assert.Equal(emoji2.Id, reaction.EmojiId);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test tests/MvcForum.Tests/MvcForum.Tests.csproj --filter "FullyQualifiedName~ReactionServiceTests" -v minimal
```

Expected: All tests fail — `ReactionService` does not exist yet.

- [ ] **Step 3: Create ReactionService with ReactAsync implementation**

`Reactions/ReactionService.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using MvcForum.Database;
using MvcForum.Database.Entities;

namespace MvcForum.Reactions;

public class ReactionService : IReactionService
{
    private readonly AppDbContext _db;

    private IReadOnlyList<Emoji>? _cachedEmojis;
    private HashSet<short>? _cachedEmojiIds;
    private DateTime _cacheLoadedAt;

    public ReactionService(AppDbContext db)
    {
        _db = db;
    }

    private async Task EnsureEmojisLoadedAsync()
    {
        if (_cachedEmojis is not null && DateTime.UtcNow - _cacheLoadedAt < TimeSpan.FromHours(1))
            return;

        _cachedEmojis = await _db.Emojis.OrderBy(e => e.SortOrder).ToListAsync();
        _cachedEmojiIds = _cachedEmojis.Select(e => e.Id).ToHashSet();
        _cacheLoadedAt = DateTime.UtcNow;
    }

    public async Task<ReactionResult> ReactAsync(Guid userId, Guid targetId, string targetType, short emojiId)
    {
        await EnsureEmojisLoadedAsync();

        if (!_cachedEmojiIds!.Contains(emojiId))
            return ReactionResult.Fail("Invalid emoji.");

        if (targetType == "post")
        {
            var existing = await _db.PostReactions
                .FirstOrDefaultAsync(r => r.PostId == targetId && r.UserId == userId);

            if (existing is null)
            {
                _db.PostReactions.Add(new PostReaction
                {
                    Id = Guid.NewGuid(),
                    PostId = targetId,
                    UserId = userId,
                    EmojiId = emojiId,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else if (existing.EmojiId == emojiId)
            {
                _db.PostReactions.Remove(existing);
            }
            else
            {
                existing.EmojiId = emojiId;
            }
        }
        else
        {
            var existing = await _db.ReplyReactions
                .FirstOrDefaultAsync(r => r.ReplyId == targetId && r.UserId == userId);

            if (existing is null)
            {
                _db.ReplyReactions.Add(new ReplyReaction
                {
                    Id = Guid.NewGuid(),
                    ReplyId = targetId,
                    UserId = userId,
                    EmojiId = emojiId,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else if (existing.EmojiId == emojiId)
            {
                _db.ReplyReactions.Remove(existing);
            }
            else
            {
                existing.EmojiId = emojiId;
            }
        }

        await _db.SaveChangesAsync();
        return ReactionResult.Ok();
    }

    public Task<ReactionSummary> GetPostReactionsAsync(Guid postId, Guid? currentUserId)
        => throw new NotImplementedException();

    public Task<Dictionary<Guid, ReactionSummary>> GetReplyReactionsAsync(IEnumerable<Guid> replyIds, Guid? currentUserId)
        => throw new NotImplementedException();
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/MvcForum.Tests/MvcForum.Tests.csproj --filter "FullyQualifiedName~ReactionServiceTests" -v minimal
```

Expected: All 7 tests pass.

- [ ] **Step 5: Commit**

```bash
git add Reactions/ReactionService.cs tests/MvcForum.Tests/Reactions/ReactionServiceTests.cs
git commit -m "feat: add ReactionService.ReactAsync with toggle/replace logic (TDD)"
```

---

### Task 6: ReactionService — query methods (TDD)

**Files:**
- Modify: `tests/MvcForum.Tests/Reactions/ReactionServiceTests.cs` (add new tests)
- Modify: `Reactions/ReactionService.cs` (implement query methods)

- [ ] **Step 1: Add failing tests for query methods**

Append the following tests to `ReactionServiceTests` (inside the class, after the existing tests):

```csharp
// ── GetPostReactionsAsync ─────────────────────────────────────────────────

[Fact]
public async Task GetPostReactionsAsync_ReturnsAllEmojisWithCounts()
{
    var emoji1 = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
    var emoji2 = await AddEmojiAsync(2, "❤️", "heart", 2);
    var user1 = await AddUserAsync();
    var user2 = await AddUserAsync();
    var post = await AddPostAsync(user1.Id);

    _db.PostReactions.AddRange(
        new PostReaction { Id = Guid.NewGuid(), PostId = post.Id, UserId = user1.Id, EmojiId = emoji1.Id, CreatedAt = DateTime.UtcNow },
        new PostReaction { Id = Guid.NewGuid(), PostId = post.Id, UserId = user2.Id, EmojiId = emoji1.Id, CreatedAt = DateTime.UtcNow }
    );
    await _db.SaveChangesAsync();

    var summary = await _service.GetPostReactionsAsync(post.Id, null);

    Assert.Equal(2, summary.Groups.Count);
    var thumbs = summary.Groups.First(g => g.EmojiId == emoji1.Id);
    Assert.Equal(2, thumbs.Count);
    var heart = summary.Groups.First(g => g.EmojiId == emoji2.Id);
    Assert.Equal(0, heart.Count);
}

[Fact]
public async Task GetPostReactionsAsync_ReturnsCurrentUserEmojiId()
{
    var emoji = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
    var user = await AddUserAsync();
    var post = await AddPostAsync(user.Id);
    _db.PostReactions.Add(new PostReaction
    {
        Id = Guid.NewGuid(), PostId = post.Id, UserId = user.Id,
        EmojiId = emoji.Id, CreatedAt = DateTime.UtcNow
    });
    await _db.SaveChangesAsync();

    var summary = await _service.GetPostReactionsAsync(post.Id, user.Id);

    Assert.Equal(emoji.Id, summary.CurrentUserEmojiId);
}

[Fact]
public async Task GetPostReactionsAsync_NoCurrentUser_CurrentUserEmojiIdIsNull()
{
    var emoji = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
    var user = await AddUserAsync();
    var post = await AddPostAsync(user.Id);
    _db.PostReactions.Add(new PostReaction
    {
        Id = Guid.NewGuid(), PostId = post.Id, UserId = user.Id,
        EmojiId = emoji.Id, CreatedAt = DateTime.UtcNow
    });
    await _db.SaveChangesAsync();

    var summary = await _service.GetPostReactionsAsync(post.Id, null);

    Assert.Null(summary.CurrentUserEmojiId);
}

// ── GetReplyReactionsAsync ────────────────────────────────────────────────

[Fact]
public async Task GetReplyReactionsAsync_ReturnsSummaryPerReply()
{
    var emoji = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
    var user = await AddUserAsync();
    var post = await AddPostAsync(user.Id);
    var reply1 = await AddReplyAsync(post.Id, user.Id);
    var reply2 = await AddReplyAsync(post.Id, user.Id);

    _db.ReplyReactions.Add(new ReplyReaction
    {
        Id = Guid.NewGuid(), ReplyId = reply1.Id, UserId = user.Id,
        EmojiId = emoji.Id, CreatedAt = DateTime.UtcNow
    });
    await _db.SaveChangesAsync();

    var result = await _service.GetReplyReactionsAsync([reply1.Id, reply2.Id], user.Id);

    Assert.Equal(2, result.Count);
    Assert.Equal(1, result[reply1.Id].Groups.First(g => g.EmojiId == emoji.Id).Count);
    Assert.Equal(emoji.Id, result[reply1.Id].CurrentUserEmojiId);
    Assert.Equal(0, result[reply2.Id].Groups.First(g => g.EmojiId == emoji.Id).Count);
    Assert.Null(result[reply2.Id].CurrentUserEmojiId);
}

[Fact]
public async Task GetReplyReactionsAsync_EmptyInput_ReturnsEmptyDictionary()
{
    await AddEmojiAsync(1, "👍", "thumbs_up", 1);

    var result = await _service.GetReplyReactionsAsync([], null);

    Assert.Empty(result);
}

// ── Cache ─────────────────────────────────────────────────────────────────

[Fact]
public async Task EnsureEmojisLoaded_ReloadsAfterOneHour()
{
    // Seed 1 emoji, trigger first cache load
    await AddEmojiAsync(1, "👍", "thumbs_up", 1);
    await _service.GetPostReactionsAsync(Guid.NewGuid(), null);

    // Add a second emoji directly to DB (bypasses cache)
    await AddEmojiAsync(2, "❤️", "heart", 2);

    // Expire the cache by reaching in with reflection
    var field = typeof(ReactionService).GetField(
        "_cacheLoadedAt",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    field!.SetValue(_service, DateTime.UtcNow.AddHours(-2));

    // Next call should reload: now 2 emoji groups returned
    var summary = await _service.GetPostReactionsAsync(Guid.NewGuid(), null);

    Assert.Equal(2, summary.Groups.Count);
}
```

- [ ] **Step 2: Run tests to verify new ones fail**

```bash
dotnet test tests/MvcForum.Tests/MvcForum.Tests.csproj --filter "FullyQualifiedName~ReactionServiceTests" -v minimal
```

Expected: The 7 existing tests still pass; the 6 new tests fail with `NotImplementedException`.

- [ ] **Step 3: Implement query methods in ReactionService**

Replace the two `throw new NotImplementedException()` stubs in `Reactions/ReactionService.cs`:

```csharp
public async Task<ReactionSummary> GetPostReactionsAsync(Guid postId, Guid? currentUserId)
{
    await EnsureEmojisLoadedAsync();

    var reactions = await _db.PostReactions
        .Where(r => r.PostId == postId)
        .ToListAsync();

    var groups = _cachedEmojis!
        .Select(e => new ReactionGroup(
            e.Id,
            e.Character,
            e.Name,
            reactions.Count(r => r.EmojiId == e.Id)))
        .ToList();

    var currentUserEmojiId = currentUserId.HasValue
        ? reactions.FirstOrDefault(r => r.UserId == currentUserId.Value)?.EmojiId
        : null;

    return new ReactionSummary(groups, currentUserEmojiId);
}

public async Task<Dictionary<Guid, ReactionSummary>> GetReplyReactionsAsync(
    IEnumerable<Guid> replyIds, Guid? currentUserId)
{
    await EnsureEmojisLoadedAsync();

    var idList = replyIds.ToList();
    if (idList.Count == 0)
        return new Dictionary<Guid, ReactionSummary>();

    var reactions = await _db.ReplyReactions
        .Where(r => idList.Contains(r.ReplyId))
        .ToListAsync();

    return idList.ToDictionary(
        replyId => replyId,
        replyId =>
        {
            var replyReactions = reactions.Where(r => r.ReplyId == replyId).ToList();
            var groups = _cachedEmojis!
                .Select(e => new ReactionGroup(
                    e.Id,
                    e.Character,
                    e.Name,
                    replyReactions.Count(r => r.EmojiId == e.Id)))
                .ToList();
            var currentUserEmojiId = currentUserId.HasValue
                ? replyReactions.FirstOrDefault(r => r.UserId == currentUserId.Value)?.EmojiId
                : null;
            return new ReactionSummary(groups, currentUserEmojiId);
        });
}
```

- [ ] **Step 4: Run all ReactionService tests**

```bash
dotnet test tests/MvcForum.Tests/MvcForum.Tests.csproj --filter "FullyQualifiedName~ReactionServiceTests" -v minimal
```

Expected: All 13 tests pass.

- [ ] **Step 5: Commit**

```bash
git add Reactions/ReactionService.cs tests/MvcForum.Tests/Reactions/ReactionServiceTests.cs
git commit -m "feat: implement ReactionService query methods and cache reload (TDD)"
```

---

### Task 7: ReactionsController (TDD)

**Files:**
- Create: `tests/MvcForum.Tests/Reactions/ReactionsControllerTests.cs`
- Create: `Controllers/ReactionsController.cs`

- [ ] **Step 1: Write failing controller tests**

`tests/MvcForum.Tests/Reactions/ReactionsControllerTests.cs`:
```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using MvcForum.Controllers;
using MvcForum.Database;
using MvcForum.Database.Entities;
using MvcForum.Reactions;
using NSubstitute;

namespace MvcForum.Tests.Reactions;

public class ReactionsControllerTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly IReactionService _reactionService;
    private readonly ReactionsController _controller;
    private readonly Guid _userId;

    public ReactionsControllerTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _reactionService = Substitute.For<IReactionService>();
        _controller = new ReactionsController(_db, _reactionService);

        _userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim("sub", _userId.ToString()),
            new Claim("role", "Creator")
        };
        var identity = new ClaimsIdentity(claims, "Bearer");

        var tempData = new TempDataDictionary(
            new DefaultHttpContext(),
            Substitute.For<ITempDataProvider>());

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        _controller.TempData = tempData;
    }

    public void Dispose() => _db.Dispose();

    // ── ReactToPost ───────────────────────────────────────────────────────────

    [Fact]
    public async Task ReactToPost_ValidEmoji_CallsServiceAndRedirects()
    {
        var postId = Guid.NewGuid();
        _reactionService.ReactAsync(_userId, postId, "post", 1)
            .Returns(ReactionResult.Ok());

        var result = await _controller.ReactToPost(postId, 1);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal($"/posts/{postId}", redirect.Url);
        await _reactionService.Received(1).ReactAsync(_userId, postId, "post", 1);
    }

    [Fact]
    public async Task ReactToPost_InvalidEmoji_SetsTempDataErrorAndRedirects()
    {
        var postId = Guid.NewGuid();
        _reactionService.ReactAsync(_userId, postId, "post", 99)
            .Returns(ReactionResult.Fail("Invalid emoji."));

        var result = await _controller.ReactToPost(postId, 99);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal($"/posts/{postId}", redirect.Url);
        Assert.Equal("Invalid emoji.", _controller.TempData["Error"]);
    }

    // ── ReactToReply ──────────────────────────────────────────────────────────

    [Fact]
    public async Task ReactToReply_ValidEmoji_CallsServiceAndRedirectsToPost()
    {
        var postId = Guid.NewGuid();
        var replyId = Guid.NewGuid();
        _db.Replies.Add(new Reply
        {
            Id = replyId,
            PostId = postId,
            AuthorId = _userId,
            Body = "Reply body",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        _reactionService.ReactAsync(_userId, replyId, "reply", 1)
            .Returns(ReactionResult.Ok());

        var result = await _controller.ReactToReply(replyId, 1);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal($"/posts/{postId}", redirect.Url);
        await _reactionService.Received(1).ReactAsync(_userId, replyId, "reply", 1);
    }

    [Fact]
    public async Task ReactToReply_InvalidEmoji_SetsTempDataErrorAndRedirects()
    {
        var postId = Guid.NewGuid();
        var replyId = Guid.NewGuid();
        _db.Replies.Add(new Reply
        {
            Id = replyId,
            PostId = postId,
            AuthorId = _userId,
            Body = "Reply body",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        _reactionService.ReactAsync(_userId, replyId, "reply", 99)
            .Returns(ReactionResult.Fail("Invalid emoji."));

        var result = await _controller.ReactToReply(replyId, 99);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal($"/posts/{postId}", redirect.Url);
        Assert.Equal("Invalid emoji.", _controller.TempData["Error"]);
    }

    [Fact]
    public async Task ReactToReply_ReplyNotFound_ReturnsNotFound()
    {
        var result = await _controller.ReactToReply(Guid.NewGuid(), 1);

        Assert.IsType<NotFoundResult>(result);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test tests/MvcForum.Tests/MvcForum.Tests.csproj --filter "FullyQualifiedName~ReactionsControllerTests" -v minimal
```

Expected: All tests fail — `ReactionsController` does not exist yet.

- [ ] **Step 3: Create ReactionsController**

`Controllers/ReactionsController.cs`:
```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MvcForum.Database;
using MvcForum.Reactions;

namespace MvcForum.Controllers;

[Route("")]
public class ReactionsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IReactionService _reactionService;

    public ReactionsController(AppDbContext db, IReactionService reactionService)
    {
        _db = db;
        _reactionService = reactionService;
    }

    [HttpPost("posts/{id:guid}/reactions")]
    [Authorize(Policy = "CreatorOrAbove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReactToPost(Guid id, short emojiId)
    {
        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _reactionService.ReactAsync(userId, id, "post", emojiId);

        if (!result.Success)
            TempData["Error"] = result.Error;

        return Redirect($"/posts/{id}");
    }

    [HttpPost("replies/{id:guid}/reactions")]
    [Authorize(Policy = "CreatorOrAbove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReactToReply(Guid id, short emojiId)
    {
        var reply = await _db.Replies.FindAsync(id);
        if (reply is null) return NotFound();

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _reactionService.ReactAsync(userId, id, "reply", emojiId);

        if (!result.Success)
            TempData["Error"] = result.Error;

        return Redirect($"/posts/{reply.PostId}");
    }
}
```

- [ ] **Step 4: Run controller tests**

```bash
dotnet test tests/MvcForum.Tests/MvcForum.Tests.csproj --filter "FullyQualifiedName~ReactionsControllerTests" -v minimal
```

Expected: All 5 tests pass.

- [ ] **Step 5: Run all tests to confirm nothing broken**

```bash
dotnet test tests/MvcForum.Tests/MvcForum.Tests.csproj -v minimal
```

Expected: All tests pass.

- [ ] **Step 6: Commit**

```bash
git add Controllers/ReactionsController.cs tests/MvcForum.Tests/Reactions/ReactionsControllerTests.cs
git commit -m "feat: add ReactionsController with post and reply reaction endpoints (TDD)"
```

---

### Task 8: Register IReactionService in Program.cs

**Files:**
- Modify: `Program.cs`

- [ ] **Step 1: Add using and register service**

Add `using MvcForum.Reactions;` to the top of `Program.cs` alongside the other using statements.

Then add the following line after the `IReplyService` registration:

```csharp
builder.Services.AddScoped<IReactionService, ReactionService>();
```

The relevant section should look like:
```csharp
builder.Services.AddScoped<IPostService, PostService>();
builder.Services.AddScoped<IReplyService, ReplyService>();
builder.Services.AddScoped<IReactionService, ReactionService>();
```

- [ ] **Step 2: Verify it builds**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 3: Commit**

```bash
git add Program.cs
git commit -m "feat: register IReactionService in DI container"
```

---

### Task 9: ReactionsPartialViewModel and _Reactions.cshtml

**Files:**
- Create: `Models/Reactions/ReactionsPartialViewModel.cs`
- Modify: `Views/_ViewImports.cshtml`
- Create: `Views/Shared/_Reactions.cshtml`

- [ ] **Step 1: Create ReactionsPartialViewModel**

`Models/Reactions/ReactionsPartialViewModel.cs`:
```csharp
using MvcForum.Reactions;

namespace MvcForum.Models.Reactions;

public class ReactionsPartialViewModel
{
    public ReactionSummary Summary { get; set; } = ReactionSummary.Empty;
    public Guid TargetId { get; set; }
    public string TargetType { get; set; } = string.Empty;
    public Guid PostId { get; set; }
}
```

- [ ] **Step 2: Add using to _ViewImports.cshtml**

Add the `Models.Reactions` namespace so partials can reference `ReactionsPartialViewModel` without fully qualifying it.

The full `Views/_ViewImports.cshtml` should be:
```razor
@using MvcForum
@using MvcForum.Models
@using MvcForum.Models.Reactions
@using MvcForum.Reactions
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
```

- [ ] **Step 3: Create _Reactions.cshtml partial**

`Views/Shared/_Reactions.cshtml`:
```razor
@model ReactionsPartialViewModel
@{
    var route = Model.TargetType == "post"
        ? $"/posts/{Model.TargetId}/reactions"
        : $"/replies/{Model.TargetId}/reactions";
    var isAuthenticated = User.Identity?.IsAuthenticated == true;
}

<div class="reactions d-flex flex-wrap gap-1 mt-2">
    @if (isAuthenticated)
    {
        @foreach (var group in Model.Summary.Groups)
        {
            var isSelected = Model.Summary.CurrentUserEmojiId == group.EmojiId;
            var btnClass = isSelected
                ? "btn btn-primary btn-sm"
                : "btn btn-outline-secondary btn-sm";
            <form method="post" action="@route" class="d-inline">
                @Html.AntiForgeryToken()
                <input type="hidden" name="emojiId" value="@group.EmojiId" />
                <button type="submit" class="@btnClass" title="@group.Name">
                    @group.Character@if (group.Count > 0){<span class="ms-1">@group.Count</span>}
                </button>
            </form>
        }
    }
    else
    {
        @foreach (var group in Model.Summary.Groups.Where(g => g.Count > 0))
        {
            <span class="btn btn-outline-secondary btn-sm disabled">
                @group.Character <span class="ms-1">@group.Count</span>
            </span>
        }
    }
</div>
```

- [ ] **Step 4: Verify it builds**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Models/Reactions/ Views/_ViewImports.cshtml Views/Shared/_Reactions.cshtml
git commit -m "feat: add ReactionsPartialViewModel and _Reactions partial view"
```

---

### Task 10: PostShowViewModel + PostController.Show — load reactions

**Files:**
- Modify: `Models/Forum/PostShowViewModel.cs`
- Modify: `Controllers/PostController.cs`

- [ ] **Step 1: Update PostShowViewModel**

Replace the entire `Models/Forum/PostShowViewModel.cs`:
```csharp
using MvcForum.Database.Entities;
using MvcForum.Forum;
using MvcForum.Reactions;

namespace MvcForum.Models.Forum;

public class PostShowViewModel
{
    public Post Post { get; set; } = null!;
    public PagedResult<Reply> Replies { get; set; } = null!;
    public CreateReplyViewModel NewReply { get; set; } = new();
    public ReactionSummary PostReactions { get; set; } = ReactionSummary.Empty;
    public Dictionary<Guid, ReactionSummary> ReplyReactions { get; set; } = new();
}
```

- [ ] **Step 2: Inject IReactionService into PostController**

In `Controllers/PostController.cs`, update the constructor and field to include `IReactionService`:

Replace:
```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Forum;
using MvcForum.Models.Forum;

namespace MvcForum.Controllers;

[Route("")]
public class PostController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPostService _postService;
    private readonly IReplyService _replyService;

    public PostController(AppDbContext db, IPostService postService, IReplyService replyService)
    {
        _db = db;
        _postService = postService;
        _replyService = replyService;
    }
```

With:
```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Forum;
using MvcForum.Models.Forum;
using MvcForum.Reactions;

namespace MvcForum.Controllers;

[Route("")]
public class PostController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPostService _postService;
    private readonly IReplyService _replyService;
    private readonly IReactionService _reactionService;

    public PostController(AppDbContext db, IPostService postService, IReplyService replyService, IReactionService reactionService)
    {
        _db = db;
        _postService = postService;
        _replyService = replyService;
        _reactionService = reactionService;
    }
```

- [ ] **Step 3: Update Show action to load reactions**

Replace the existing `Show` action:
```csharp
[HttpGet("posts/{id:guid}")]
public async Task<IActionResult> Show(Guid id, int page = 1)
{
    var post = await _postService.GetPostAsync(id);
    if (post is null) return NotFound();

    var replies = await _replyService.GetRepliesByPostAsync(id, page, pageSize: 20);
    return View(new PostShowViewModel { Post = post, Replies = replies });
}
```

With:
```csharp
[HttpGet("posts/{id:guid}")]
public async Task<IActionResult> Show(Guid id, int page = 1)
{
    var post = await _postService.GetPostAsync(id);
    if (post is null) return NotFound();

    var replies = await _replyService.GetRepliesByPostAsync(id, page, pageSize: 20);

    var currentUserIdStr = User.FindFirst("sub")?.Value;
    var currentUserId = currentUserIdStr is not null ? Guid.Parse(currentUserIdStr) : (Guid?)null;

    var postReactions = await _reactionService.GetPostReactionsAsync(id, currentUserId);
    var replyReactions = await _reactionService.GetReplyReactionsAsync(
        replies.Items.Select(r => r.Id), currentUserId);

    return View(new PostShowViewModel
    {
        Post = post,
        Replies = replies,
        PostReactions = postReactions,
        ReplyReactions = replyReactions
    });
}
```

- [ ] **Step 4: Verify it builds**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Models/Forum/PostShowViewModel.cs Controllers/PostController.cs
git commit -m "feat: load reactions in PostController.Show and extend PostShowViewModel"
```

---

### Task 11: Render reactions in Post/Show.cshtml

**Files:**
- Modify: `Views/Post/Show.cshtml`

- [ ] **Step 1: Add reactions below the post body**

In `Views/Post/Show.cshtml`, find the post body paragraph:
```razor
    <p class="mt-3" style="white-space: pre-wrap">@Model.Post.Body</p>
```

Replace with:
```razor
    <p class="mt-3" style="white-space: pre-wrap">@Model.Post.Body</p>
    <partial name="_Reactions" model="@(new ReactionsPartialViewModel { Summary = Model.PostReactions, TargetId = Model.Post.Id, TargetType = "post", PostId = Model.Post.Id })" />
```

- [ ] **Step 2: Add reactions inside each reply card**

Find the reply body paragraph inside the `@foreach (var reply in Model.Replies.Items)` loop:
```razor
            <p class="mt-2 mb-0" style="white-space: pre-wrap">@reply.Body</p>
```

Replace with:
```razor
            <p class="mt-2 mb-0" style="white-space: pre-wrap">@reply.Body</p>
            <partial name="_Reactions" model="@(new ReactionsPartialViewModel { Summary = Model.ReplyReactions.GetValueOrDefault(reply.Id, ReactionSummary.Empty), TargetId = reply.Id, TargetType = "reply", PostId = Model.Post.Id })" />
```

- [ ] **Step 3: Verify it builds**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Run all tests**

```bash
dotnet test tests/MvcForum.Tests/MvcForum.Tests.csproj -v minimal
```

Expected: All tests pass.

- [ ] **Step 5: Smoke test in browser**

Start the app and verify:

```bash
dotnet run --project MvcForum.csproj
```

1. Navigate to a post — all 12 emoji buttons render below the post body and below each reply (when signed in).
2. Click an emoji — page reloads, the emoji pill shows count 1 and is highlighted.
3. Click the same emoji again — reaction is removed, count disappears.
4. Click a different emoji — old reaction replaced, new emoji is highlighted.
5. Sign out — only reacted emojis with count > 0 show as read-only pills (no buttons).

- [ ] **Step 6: Commit**

```bash
git add Views/Post/Show.cshtml
git commit -m "feat: render emoji reactions on post and reply cards in Show view"
```
