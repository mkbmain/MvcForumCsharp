# Posts & Replies Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add categories, posts, and replies to the forum with 5000-char limits enforced at DB and controller level, a 30-minute edit window, ban/timeout enforcement on all write actions, and paginated views.

**Architecture:** Service layer (`PostService`, `ReplyService`) handles all business logic; thin controllers call services and render views. `TimeoutCheckFilter` (already implemented) is applied to all write action endpoints. Ban checks are re-fetched from DB inside each service as defence-in-depth. EF Core `HasMaxLength(5000)` enforces the limit at the DB level; `[MaxLength(5000)]` on view models enforces it at the controller level.

**Tech Stack:** ASP.NET Core 10, EF Core 10 + Npgsql (PostgreSQL), xUnit, Microsoft.EntityFrameworkCore.InMemory (tests), Bootstrap 5 (views)

---

## File Map

| Action | File | Purpose |
|--------|------|---------|
| Create | `Database/Entities/Category.cs` | Category entity (short PK) |
| Create | `Database/Entities/Post.cs` | Post entity |
| Create | `Database/Entities/Reply.cs` | Reply entity |
| Modify | `Database/Entities/User.cs` | Add Posts + Replies nav collections |
| Modify | `Database/AppDbContext.cs` | Add DbSets + model config for all three entities |
| Create | `Database/Migrations/` | EF Core migration (generated) |
| Create | `Forum/PostResult.cs` | Result type for post operations |
| Create | `Forum/ReplyResult.cs` | Result type for reply operations |
| Create | `Forum/PagedResult.cs` | Generic pagination wrapper |
| Create | `Forum/IPostService.cs` | Post service interface |
| Create | `Forum/PostService.cs` | Post service implementation |
| Create | `Forum/IReplyService.cs` | Reply service interface |
| Create | `Forum/ReplyService.cs` | Reply service implementation |
| Modify | `Program.cs` | Register services + seed categories |
| Create | `Controllers/CategoryController.cs` | Category listing |
| Create | `Controllers/PostController.cs` | Post create/show/edit |
| Create | `Controllers/ReplyController.cs` | Reply create/edit |
| Create | `Models/Forum/CreatePostViewModel.cs` | Create post form model |
| Create | `Models/Forum/EditPostViewModel.cs` | Edit post form model |
| Create | `Models/Forum/CategoryPostsViewModel.cs` | Category page view model |
| Create | `Models/Forum/PostShowViewModel.cs` | Post detail page view model |
| Create | `Models/Forum/CreateReplyViewModel.cs` | Create reply form model |
| Create | `Models/Forum/EditReplyViewModel.cs` | Edit reply form model |
| Create | `Views/Category/Index.cshtml` | All categories list |
| Create | `Views/Post/Index.cshtml` | Posts in a category |
| Create | `Views/Post/Create.cshtml` | Create post form |
| Create | `Views/Post/Show.cshtml` | Post + paginated replies |
| Create | `Views/Post/Edit.cshtml` | Edit post body |
| Create | `Views/Reply/Edit.cshtml` | Edit reply body |
| Create | `tests/MvcForum.Tests/Forum/PostServiceTests.cs` | PostService unit tests |
| Create | `tests/MvcForum.Tests/Forum/ReplyServiceTests.cs` | ReplyService unit tests |

---

### Task 1: Category, Post, Reply entities

**Files:**
- Create: `Database/Entities/Category.cs`
- Create: `Database/Entities/Post.cs`
- Create: `Database/Entities/Reply.cs`

- [ ] **Step 1: Create Category entity**

`Database/Entities/Category.cs`:
```csharp
namespace MvcForum.Database.Entities;

public class Category
{
    public short Id { get; set; }

    public string Name { get; set; } = null!;

    public string Slug { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<Post> Posts { get; set; } = new List<Post>();
}
```

- [ ] **Step 2: Create Post entity**

`Database/Entities/Post.cs`:
```csharp
namespace MvcForum.Database.Entities;

public class Post
{
    public Guid Id { get; set; }

    public short CategoryId { get; set; }

    public Guid AuthorId { get; set; }

    public string Title { get; set; } = null!;

    public string Body { get; set; } = null!;

    public DateTime LastActivityAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Category Category { get; set; } = null!;

    public virtual User Author { get; set; } = null!;

    public virtual ICollection<Reply> Replies { get; set; } = new List<Reply>();
}
```

- [ ] **Step 3: Create Reply entity**

`Database/Entities/Reply.cs`:
```csharp
namespace MvcForum.Database.Entities;

public class Reply
{
    public Guid Id { get; set; }

    public Guid PostId { get; set; }

    public Guid AuthorId { get; set; }

    public string Body { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual Post Post { get; set; } = null!;

    public virtual User Author { get; set; } = null!;
}
```

- [ ] **Step 4: Verify it compiles**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Database/Entities/Category.cs Database/Entities/Post.cs Database/Entities/Reply.cs
git commit -m "feat: add Category, Post, Reply entities"
```

---

### Task 2: Wire entities into User and AppDbContext

**Files:**
- Modify: `Database/Entities/User.cs`
- Modify: `Database/AppDbContext.cs`

- [ ] **Step 1: Add nav collections to User**

In `Database/Entities/User.cs`, add these two nav properties before the closing brace:

```csharp
    public virtual ICollection<Post> Posts { get; set; } = new List<Post>();

    public virtual ICollection<Reply> Replies { get; set; } = new List<Reply>();
```

The full file should now read:
```csharp
using System;
using System.Collections.Generic;

namespace MvcForum.Database.Entities;

public partial class User
{
    public Guid Id { get; set; }

    public string Email { get; set; } = null!;

    public Role Role { get; set; } = Role.Creator;

    public bool IsBanned { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<MagicLinkToken> MagicLinkTokens { get; set; } = new List<MagicLinkToken>();

    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    public virtual ModPermissions? ModPermissions { get; set; }

    public virtual ICollection<UserTimeout> IssuedTimeouts { get; set; } = new List<UserTimeout>();

    public virtual ICollection<UserTimeout> ReceivedTimeouts { get; set; } = new List<UserTimeout>();

    public virtual ICollection<Post> Posts { get; set; } = new List<Post>();

    public virtual ICollection<Reply> Replies { get; set; } = new List<Reply>();
}
```

- [ ] **Step 2: Add DbSets to AppDbContext**

In `Database/AppDbContext.cs`, add three new DbSet properties after the existing ones (after `public virtual DbSet<UserTimeout> UserTimeouts { get; set; }`):

```csharp
    public virtual DbSet<Category> Categories { get; set; }

    public virtual DbSet<Post> Posts { get; set; }

    public virtual DbSet<Reply> Replies { get; set; }
```

- [ ] **Step 3: Add model config for Category, Post, Reply in OnModelCreating**

In `Database/AppDbContext.cs`, inside `OnModelCreating`, add these three blocks immediately before the `OnModelCreatingPartial(modelBuilder);` call:

```csharp
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("categories_pkey");

            entity.ToTable("categories");

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();
            entity.Property(e => e.Name)
                .HasMaxLength(100)
                .HasColumnName("name");
            entity.Property(e => e.Slug)
                .HasMaxLength(100)
                .HasColumnName("slug");
            entity.HasIndex(e => e.Slug, "categories_slug_key").IsUnique();
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<Post>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("posts_pkey");

            entity.ToTable("posts");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.AuthorId).HasColumnName("author_id");
            entity.Property(e => e.Title)
                .HasMaxLength(150)
                .HasColumnName("title");
            entity.Property(e => e.Body)
                .HasMaxLength(5000)
                .HasColumnName("body");
            entity.Property(e => e.LastActivityAt).HasColumnName("last_activity_at");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");

            entity.HasOne(d => d.Category)
                .WithMany(p => p.Posts)
                .HasForeignKey(d => d.CategoryId)
                .HasConstraintName("posts_category_id_fkey");

            entity.HasOne(d => d.Author)
                .WithMany(p => p.Posts)
                .HasForeignKey(d => d.AuthorId)
                .HasConstraintName("posts_author_id_fkey");
        });

        modelBuilder.Entity<Reply>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("replies_pkey");

            entity.ToTable("replies");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.AuthorId).HasColumnName("author_id");
            entity.Property(e => e.Body)
                .HasMaxLength(5000)
                .HasColumnName("body");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");

            entity.HasOne(d => d.Post)
                .WithMany(p => p.Replies)
                .HasForeignKey(d => d.PostId)
                .HasConstraintName("replies_post_id_fkey");

            entity.HasOne(d => d.Author)
                .WithMany(p => p.Replies)
                .HasForeignKey(d => d.AuthorId)
                .HasConstraintName("replies_author_id_fkey");
        });
```

- [ ] **Step 4: Verify it compiles and all existing tests pass**

```bash
dotnet build MvcForum.csproj
dotnet test tests/MvcForum.Tests/
```

Expected: Build succeeded, 42 tests pass.

- [ ] **Step 5: Commit**

```bash
git add Database/Entities/User.cs Database/AppDbContext.cs
git commit -m "feat: wire Category, Post, Reply into AppDbContext and User"
```

---

### Task 3: EF Core migration

**Files:**
- Create: `Database/Migrations/` (generated)

- [ ] **Step 1: Generate the migration**

Run from the repo root:
```bash
dotnet ef migrations add AddPostsAndReplies --output-dir Database/Migrations
```

Expected: `Build started... Done. To undo this action, use 'ef migrations remove'`

Three files are generated under `Database/Migrations/`:
- `<timestamp>_AddPostsAndReplies.cs`
- `<timestamp>_AddPostsAndReplies.Designer.cs`
- Updated `AppDbContextModelSnapshot.cs`

- [ ] **Step 2: Apply migration to database**

```bash
dotnet ef database update
```

Expected: `Applying migration '<timestamp>_AddPostsAndReplies'. Done.`

If the DB has no `__EFMigrationsHistory` table yet, seed it as described in Task 5 of the roles plan, then run `dotnet ef database update`.

- [ ] **Step 3: Commit migration files**

```bash
git add Database/Migrations/
git commit -m "feat: add EF Core migration for categories, posts, replies"
```

---

### Task 4: PagedResult + result types

**Files:**
- Create: `Forum/PagedResult.cs`
- Create: `Forum/PostResult.cs`
- Create: `Forum/ReplyResult.cs`

- [ ] **Step 1: Create PagedResult**

`Forum/PagedResult.cs`:
```csharp
namespace MvcForum.Forum;

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}
```

- [ ] **Step 2: Create PostResult**

`Forum/PostResult.cs`:
```csharp
namespace MvcForum.Forum;

public record PostResult(bool Success, string? Error = null)
{
    public static PostResult Ok() => new(true);
    public static PostResult Fail(string error) => new(false, error);
}
```

- [ ] **Step 3: Create ReplyResult**

`Forum/ReplyResult.cs`:
```csharp
namespace MvcForum.Forum;

public record ReplyResult(bool Success, string? Error = null)
{
    public static ReplyResult Ok() => new(true);
    public static ReplyResult Fail(string error) => new(false, error);
}
```

- [ ] **Step 4: Verify it compiles**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Forum/PagedResult.cs Forum/PostResult.cs Forum/ReplyResult.cs
git commit -m "feat: add PagedResult, PostResult, ReplyResult shared types"
```

---

### Task 5: PostService (TDD)

**Files:**
- Create: `Forum/IPostService.cs`
- Create: `Forum/PostService.cs`
- Create: `tests/MvcForum.Tests/Forum/PostServiceTests.cs`

- [ ] **Step 1: Write failing tests**

Create `tests/MvcForum.Tests/Forum/PostServiceTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using MvcForum.Database;
using MvcForum.Database.Entities;
using MvcForum.Forum;

namespace MvcForum.Tests.Forum;

public class PostServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly PostService _service;

    public PostServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _service = new PostService(_db);
    }

    public void Dispose() => _db.Dispose();

    private async Task<User> AddUserAsync(Role role = Role.Creator, bool isBanned = false)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{Guid.NewGuid()}@test.com",
            Role = role,
            IsBanned = isBanned,
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }

    private async Task<Category> AddCategoryAsync()
    {
        var category = new Category
        {
            Name = "General",
            Slug = "general",
            CreatedAt = DateTime.UtcNow
        };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();
        return category;
    }

    [Fact]
    public async Task CreatePostAsync_Creator_Succeeds()
    {
        var user = await AddUserAsync(Role.Creator);
        var category = await AddCategoryAsync();

        var result = await _service.CreatePostAsync(user.Id, category.Id, "Hello World", "Post body");

        Assert.True(result.Success);
        Assert.Equal(1, await _db.Posts.CountAsync());
        var post = await _db.Posts.FirstAsync();
        Assert.Equal(user.Id, post.AuthorId);
        Assert.Equal(category.Id, post.CategoryId);
        Assert.Equal(post.CreatedAt, post.LastActivityAt);
    }

    [Fact]
    public async Task CreatePostAsync_BannedUser_Fails()
    {
        var user = await AddUserAsync(isBanned: true);
        var category = await AddCategoryAsync();

        var result = await _service.CreatePostAsync(user.Id, category.Id, "Hello", "Body");

        Assert.False(result.Success);
        Assert.Equal(0, await _db.Posts.CountAsync());
    }

    [Fact]
    public async Task EditPostAsync_AuthorWithinWindow_Succeeds()
    {
        var user = await AddUserAsync();
        var category = await AddCategoryAsync();
        var post = new Post
        {
            Id = Guid.NewGuid(),
            CategoryId = category.Id,
            AuthorId = user.Id,
            Title = "Title",
            Body = "Original body",
            LastActivityAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();

        var result = await _service.EditPostAsync(user.Id, post.Id, "Updated body");

        Assert.True(result.Success);
        var updated = await _db.Posts.FindAsync(post.Id);
        Assert.Equal("Updated body", updated!.Body);
    }

    [Fact]
    public async Task EditPostAsync_AfterWindow_Fails()
    {
        var user = await AddUserAsync();
        var category = await AddCategoryAsync();
        var post = new Post
        {
            Id = Guid.NewGuid(),
            CategoryId = category.Id,
            AuthorId = user.Id,
            Title = "Title",
            Body = "Original body",
            LastActivityAt = DateTime.UtcNow.AddMinutes(-31),
            CreatedAt = DateTime.UtcNow.AddMinutes(-31)
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();

        var result = await _service.EditPostAsync(user.Id, post.Id, "Updated body");

        Assert.False(result.Success);
        Assert.Contains("30 minutes", result.Error);
        var unchanged = await _db.Posts.FindAsync(post.Id);
        Assert.Equal("Original body", unchanged!.Body);
    }

    [Fact]
    public async Task EditPostAsync_NonAuthor_Fails()
    {
        var author = await AddUserAsync();
        var other = await AddUserAsync();
        var category = await AddCategoryAsync();
        var post = new Post
        {
            Id = Guid.NewGuid(),
            CategoryId = category.Id,
            AuthorId = author.Id,
            Title = "Title",
            Body = "Original body",
            LastActivityAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();

        var result = await _service.EditPostAsync(other.Id, post.Id, "Updated body");

        Assert.False(result.Success);
        var unchanged = await _db.Posts.FindAsync(post.Id);
        Assert.Equal("Original body", unchanged!.Body);
    }

    [Fact]
    public async Task GetPostsByCategoryAsync_ReturnsPagedOrderedByLastActivityDesc()
    {
        var user = await AddUserAsync();
        var category = await AddCategoryAsync();
        var now = DateTime.UtcNow;

        _db.Posts.AddRange(
            new Post { Id = Guid.NewGuid(), CategoryId = category.Id, AuthorId = user.Id, Title = "Oldest", Body = "B", LastActivityAt = now.AddHours(-2), CreatedAt = now.AddHours(-2) },
            new Post { Id = Guid.NewGuid(), CategoryId = category.Id, AuthorId = user.Id, Title = "Middle", Body = "B", LastActivityAt = now.AddHours(-1), CreatedAt = now.AddHours(-1) },
            new Post { Id = Guid.NewGuid(), CategoryId = category.Id, AuthorId = user.Id, Title = "Newest", Body = "B", LastActivityAt = now, CreatedAt = now }
        );
        await _db.SaveChangesAsync();

        var result = await _service.GetPostsByCategoryAsync(category.Id, page: 1, pageSize: 2);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal("Newest", result.Items[0].Title);
        Assert.Equal("Middle", result.Items[1].Title);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
        Assert.True(result.HasNextPage);
        Assert.False(result.HasPreviousPage);
    }
}
```

- [ ] **Step 2: Run to verify failure**

```bash
dotnet test tests/MvcForum.Tests/ --filter "FullyQualifiedName~PostServiceTests"
```

Expected: Compile errors — `PostService`, `IPostService` do not exist.

- [ ] **Step 3: Create IPostService**

`Forum/IPostService.cs`:
```csharp
using MvcForum.Database.Entities;

namespace MvcForum.Forum;

public interface IPostService
{
    Task<PostResult> CreatePostAsync(Guid authorId, short categoryId, string title, string body);
    Task<PostResult> EditPostAsync(Guid authorId, Guid postId, string body);
    Task<PagedResult<Post>> GetPostsByCategoryAsync(short categoryId, int page, int pageSize);
    Task<Post?> GetPostAsync(Guid postId);
}
```

- [ ] **Step 4: Implement PostService**

`Forum/PostService.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using MvcForum.Database;
using MvcForum.Database.Entities;

namespace MvcForum.Forum;

public class PostService : IPostService
{
    private readonly AppDbContext _db;

    public PostService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PostResult> CreatePostAsync(Guid authorId, short categoryId, string title, string body)
    {
        var author = await _db.Users.FirstOrDefaultAsync(u => u.Id == authorId);
        if (author is null) return PostResult.Fail("User not found.");
        if (author.IsBanned) return PostResult.Fail("Banned users cannot create posts.");

        var now = DateTime.UtcNow;
        _db.Posts.Add(new Post
        {
            Id = Guid.NewGuid(),
            CategoryId = categoryId,
            AuthorId = authorId,
            Title = title,
            Body = body,
            LastActivityAt = now,
            CreatedAt = now
        });
        await _db.SaveChangesAsync();
        return PostResult.Ok();
    }

    public async Task<PostResult> EditPostAsync(Guid authorId, Guid postId, string body)
    {
        var author = await _db.Users.FirstOrDefaultAsync(u => u.Id == authorId);
        if (author is null) return PostResult.Fail("User not found.");
        if (author.IsBanned) return PostResult.Fail("Banned users cannot edit posts.");

        var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId);
        if (post is null) return PostResult.Fail("Post not found.");
        if (post.AuthorId != authorId) return PostResult.Fail("You can only edit your own posts.");
        if (DateTime.UtcNow - post.CreatedAt > TimeSpan.FromMinutes(30))
            return PostResult.Fail("Posts cannot be edited more than 30 minutes after creation.");

        post.Body = body;
        await _db.SaveChangesAsync();
        return PostResult.Ok();
    }

    public async Task<PagedResult<Post>> GetPostsByCategoryAsync(short categoryId, int page, int pageSize)
    {
        var query = _db.Posts
            .Where(p => p.CategoryId == categoryId)
            .OrderByDescending(p => p.LastActivityAt);

        var total = await query.CountAsync();
        var totalPages = (int)Math.Ceiling((double)total / pageSize);
        var clampedPage = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

        var items = await query
            .Skip((clampedPage - 1) * pageSize)
            .Take(pageSize)
            .Include(p => p.Author)
            .ToListAsync();

        return new PagedResult<Post>(items, clampedPage, pageSize, total);
    }

    public async Task<Post?> GetPostAsync(Guid postId)
    {
        return await _db.Posts
            .Include(p => p.Author)
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == postId);
    }
}
```

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/MvcForum.Tests/ --filter "FullyQualifiedName~PostServiceTests"
```

Expected: All 6 tests pass.

- [ ] **Step 6: Run full suite to verify nothing broken**

```bash
dotnet test tests/MvcForum.Tests/
```

Expected: All 48 tests pass.

- [ ] **Step 7: Commit**

```bash
git add Forum/IPostService.cs Forum/PostService.cs tests/MvcForum.Tests/Forum/PostServiceTests.cs
git commit -m "feat: add PostService with create, edit, and paginated list (TDD)"
```

---

### Task 6: ReplyService (TDD)

**Files:**
- Create: `Forum/IReplyService.cs`
- Create: `Forum/ReplyService.cs`
- Create: `tests/MvcForum.Tests/Forum/ReplyServiceTests.cs`

- [ ] **Step 1: Write failing tests**

Create `tests/MvcForum.Tests/Forum/ReplyServiceTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using MvcForum.Database;
using MvcForum.Database.Entities;
using MvcForum.Forum;

namespace MvcForum.Tests.Forum;

public class ReplyServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ReplyService _service;

    public ReplyServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _service = new ReplyService(_db);
    }

    public void Dispose() => _db.Dispose();

    private async Task<User> AddUserAsync(bool isBanned = false)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{Guid.NewGuid()}@test.com",
            Role = Role.Creator,
            IsBanned = isBanned,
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
            Body = "Post body",
            LastActivityAt = DateTime.UtcNow.AddHours(-1),
            CreatedAt = DateTime.UtcNow.AddHours(-1)
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();
        return post;
    }

    [Fact]
    public async Task CreateReplyAsync_Creator_Succeeds()
    {
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);

        var result = await _service.CreateReplyAsync(user.Id, post.Id, "Great post!");

        Assert.True(result.Success);
        Assert.Equal(1, await _db.Replies.CountAsync());
        var reply = await _db.Replies.FirstAsync();
        Assert.Equal(user.Id, reply.AuthorId);
        Assert.Equal(post.Id, reply.PostId);
    }

    [Fact]
    public async Task CreateReplyAsync_BannedUser_Fails()
    {
        var owner = await AddUserAsync();
        var banned = await AddUserAsync(isBanned: true);
        var post = await AddPostAsync(owner.Id);

        var result = await _service.CreateReplyAsync(banned.Id, post.Id, "Reply body");

        Assert.False(result.Success);
        Assert.Equal(0, await _db.Replies.CountAsync());
    }

    [Fact]
    public async Task CreateReplyAsync_UpdatesPostLastActivityAt()
    {
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        var activityBefore = post.LastActivityAt;

        await _service.CreateReplyAsync(user.Id, post.Id, "Reply body");

        var updated = await _db.Posts.FindAsync(post.Id);
        Assert.True(updated!.LastActivityAt > activityBefore);
    }

    [Fact]
    public async Task EditReplyAsync_AuthorWithinWindow_Succeeds()
    {
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        var reply = new Reply
        {
            Id = Guid.NewGuid(),
            PostId = post.Id,
            AuthorId = user.Id,
            Body = "Original reply",
            CreatedAt = DateTime.UtcNow
        };
        _db.Replies.Add(reply);
        await _db.SaveChangesAsync();

        var result = await _service.EditReplyAsync(user.Id, reply.Id, "Updated reply");

        Assert.True(result.Success);
        var updated = await _db.Replies.FindAsync(reply.Id);
        Assert.Equal("Updated reply", updated!.Body);
    }

    [Fact]
    public async Task EditReplyAsync_AfterWindow_Fails()
    {
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        var reply = new Reply
        {
            Id = Guid.NewGuid(),
            PostId = post.Id,
            AuthorId = user.Id,
            Body = "Original reply",
            CreatedAt = DateTime.UtcNow.AddMinutes(-31)
        };
        _db.Replies.Add(reply);
        await _db.SaveChangesAsync();

        var result = await _service.EditReplyAsync(user.Id, reply.Id, "Updated reply");

        Assert.False(result.Success);
        Assert.Contains("30 minutes", result.Error);
        var unchanged = await _db.Replies.FindAsync(reply.Id);
        Assert.Equal("Original reply", unchanged!.Body);
    }

    [Fact]
    public async Task EditReplyAsync_NonAuthor_Fails()
    {
        var author = await AddUserAsync();
        var other = await AddUserAsync();
        var post = await AddPostAsync(author.Id);
        var reply = new Reply
        {
            Id = Guid.NewGuid(),
            PostId = post.Id,
            AuthorId = author.Id,
            Body = "Original reply",
            CreatedAt = DateTime.UtcNow
        };
        _db.Replies.Add(reply);
        await _db.SaveChangesAsync();

        var result = await _service.EditReplyAsync(other.Id, reply.Id, "Updated reply");

        Assert.False(result.Success);
        var unchanged = await _db.Replies.FindAsync(reply.Id);
        Assert.Equal("Original reply", unchanged!.Body);
    }

    [Fact]
    public async Task GetRepliesByPostAsync_ReturnsPagedOrderedByCreatedAtDesc()
    {
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);
        var now = DateTime.UtcNow;

        _db.Replies.AddRange(
            new Reply { Id = Guid.NewGuid(), PostId = post.Id, AuthorId = user.Id, Body = "First",  CreatedAt = now.AddMinutes(-10) },
            new Reply { Id = Guid.NewGuid(), PostId = post.Id, AuthorId = user.Id, Body = "Second", CreatedAt = now.AddMinutes(-5) },
            new Reply { Id = Guid.NewGuid(), PostId = post.Id, AuthorId = user.Id, Body = "Third",  CreatedAt = now }
        );
        await _db.SaveChangesAsync();

        var result = await _service.GetRepliesByPostAsync(post.Id, page: 1, pageSize: 2);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal("Third", result.Items[0].Body);
        Assert.Equal("Second", result.Items[1].Body);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
    }
}
```

- [ ] **Step 2: Run to verify failure**

```bash
dotnet test tests/MvcForum.Tests/ --filter "FullyQualifiedName~ReplyServiceTests"
```

Expected: Compile errors — `ReplyService`, `IReplyService` do not exist.

- [ ] **Step 3: Create IReplyService**

`Forum/IReplyService.cs`:
```csharp
using MvcForum.Database.Entities;

namespace MvcForum.Forum;

public interface IReplyService
{
    Task<ReplyResult> CreateReplyAsync(Guid authorId, Guid postId, string body);
    Task<ReplyResult> EditReplyAsync(Guid authorId, Guid replyId, string body);
    Task<PagedResult<Reply>> GetRepliesByPostAsync(Guid postId, int page, int pageSize);
}
```

- [ ] **Step 4: Implement ReplyService**

`Forum/ReplyService.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using MvcForum.Database;
using MvcForum.Database.Entities;

namespace MvcForum.Forum;

public class ReplyService : IReplyService
{
    private readonly AppDbContext _db;

    public ReplyService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ReplyResult> CreateReplyAsync(Guid authorId, Guid postId, string body)
    {
        var author = await _db.Users.FirstOrDefaultAsync(u => u.Id == authorId);
        if (author is null) return ReplyResult.Fail("User not found.");
        if (author.IsBanned) return ReplyResult.Fail("Banned users cannot create replies.");

        var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId);
        if (post is null) return ReplyResult.Fail("Post not found.");

        var now = DateTime.UtcNow;
        _db.Replies.Add(new Reply
        {
            Id = Guid.NewGuid(),
            PostId = postId,
            AuthorId = authorId,
            Body = body,
            CreatedAt = now
        });
        post.LastActivityAt = now;
        await _db.SaveChangesAsync();
        return ReplyResult.Ok();
    }

    public async Task<ReplyResult> EditReplyAsync(Guid authorId, Guid replyId, string body)
    {
        var author = await _db.Users.FirstOrDefaultAsync(u => u.Id == authorId);
        if (author is null) return ReplyResult.Fail("User not found.");
        if (author.IsBanned) return ReplyResult.Fail("Banned users cannot edit replies.");

        var reply = await _db.Replies.FirstOrDefaultAsync(r => r.Id == replyId);
        if (reply is null) return ReplyResult.Fail("Reply not found.");
        if (reply.AuthorId != authorId) return ReplyResult.Fail("You can only edit your own replies.");
        if (DateTime.UtcNow - reply.CreatedAt > TimeSpan.FromMinutes(30))
            return ReplyResult.Fail("Replies cannot be edited more than 30 minutes after creation.");

        reply.Body = body;
        await _db.SaveChangesAsync();
        return ReplyResult.Ok();
    }

    public async Task<PagedResult<Reply>> GetRepliesByPostAsync(Guid postId, int page, int pageSize)
    {
        var query = _db.Replies
            .Where(r => r.PostId == postId)
            .OrderByDescending(r => r.CreatedAt);

        var total = await query.CountAsync();
        var totalPages = (int)Math.Ceiling((double)total / pageSize);
        var clampedPage = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

        var items = await query
            .Skip((clampedPage - 1) * pageSize)
            .Take(pageSize)
            .Include(r => r.Author)
            .ToListAsync();

        return new PagedResult<Reply>(items, clampedPage, pageSize, total);
    }
}
```

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/MvcForum.Tests/ --filter "FullyQualifiedName~ReplyServiceTests"
```

Expected: All 7 tests pass.

- [ ] **Step 6: Run full suite**

```bash
dotnet test tests/MvcForum.Tests/
```

Expected: All 55 tests pass.

- [ ] **Step 7: Commit**

```bash
git add Forum/IReplyService.cs Forum/ReplyService.cs tests/MvcForum.Tests/Forum/ReplyServiceTests.cs
git commit -m "feat: add ReplyService with create, edit, and paginated list (TDD)"
```

---

### Task 7: Register services and seed categories in Program.cs

**Files:**
- Modify: `Program.cs`

- [ ] **Step 1: Add service registrations**

In `Program.cs`, after `builder.Services.AddScoped<TimeoutCheckFilter>();`, add:

```csharp
builder.Services.AddScoped<IPostService, PostService>();
builder.Services.AddScoped<IReplyService, ReplyService>();
```

Also add these usings at the top of `Program.cs` (after existing usings):
```csharp
using MvcForum.Database.Entities;
using MvcForum.Forum;
```

- [ ] **Step 2: Add category seeding**

In `Program.cs`, between `var app = builder.Build();` and `if (!app.Environment.IsDevelopment())`, add:

```csharp
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.Categories.Any())
    {
        db.Categories.AddRange(
            new Category { Name = "General",       Slug = "general",       CreatedAt = DateTime.UtcNow },
            new Category { Name = "Announcements", Slug = "announcements", CreatedAt = DateTime.UtcNow }
        );
        db.SaveChanges();
    }
}
```

- [ ] **Step 3: Verify it compiles**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add Program.cs
git commit -m "feat: register PostService, ReplyService and seed default categories"
```

---

### Task 8: CategoryController and view

**Files:**
- Create: `Controllers/CategoryController.cs`
- Create: `Views/Category/Index.cshtml`

- [ ] **Step 1: Create CategoryController**

`Controllers/CategoryController.cs`:
```csharp
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcForum.Database;

namespace MvcForum.Controllers;

[Route("categories")]
public class CategoryController : Controller
{
    private readonly AppDbContext _db;

    public CategoryController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var categories = await _db.Categories
            .OrderBy(c => c.Name)
            .ToListAsync();
        return View(categories);
    }
}
```

- [ ] **Step 2: Create Views/Category/Index.cshtml**

```cshtml
@using MvcForum.Database.Entities
@model List<Category>
@{
    ViewData["Title"] = "Categories";
}

<h2 class="mb-4">Categories</h2>

@if (!Model.Any())
{
    <p class="text-muted">No categories yet.</p>
}
else
{
    <div class="list-group">
        @foreach (var category in Model)
        {
            <a href="/categories/@category.Slug" class="list-group-item list-group-item-action">
                <h5 class="mb-1">@category.Name</h5>
            </a>
        }
    </div>
}
```

- [ ] **Step 3: Verify it compiles**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add Controllers/CategoryController.cs Views/Category/Index.cshtml
git commit -m "feat: add CategoryController and category list view"
```

---

### Task 9: PostController, view models, and views

**Files:**
- Create: `Models/Forum/CreatePostViewModel.cs`
- Create: `Models/Forum/EditPostViewModel.cs`
- Create: `Models/Forum/CategoryPostsViewModel.cs`
- Create: `Models/Forum/PostShowViewModel.cs`
- Create: `Models/Forum/CreateReplyViewModel.cs`
- Create: `Controllers/PostController.cs`
- Create: `Views/Post/Index.cshtml`
- Create: `Views/Post/Create.cshtml`
- Create: `Views/Post/Show.cshtml`
- Create: `Views/Post/Edit.cshtml`

- [ ] **Step 1: Create view models**

`Models/Forum/CreatePostViewModel.cs`:
```csharp
using System.ComponentModel.DataAnnotations;

namespace MvcForum.Models.Forum;

public class CreatePostViewModel
{
    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(5000)]
    public string Body { get; set; } = string.Empty;
}
```

`Models/Forum/EditPostViewModel.cs`:
```csharp
using System.ComponentModel.DataAnnotations;

namespace MvcForum.Models.Forum;

public class EditPostViewModel
{
    [Required]
    [MaxLength(5000)]
    public string Body { get; set; } = string.Empty;
}
```

`Models/Forum/CategoryPostsViewModel.cs`:
```csharp
using MvcForum.Database.Entities;
using MvcForum.Forum;

namespace MvcForum.Models.Forum;

public class CategoryPostsViewModel
{
    public Category Category { get; set; } = null!;
    public PagedResult<Post> Posts { get; set; } = null!;
}
```

`Models/Forum/PostShowViewModel.cs`:
```csharp
using MvcForum.Database.Entities;
using MvcForum.Forum;

namespace MvcForum.Models.Forum;

public class PostShowViewModel
{
    public Post Post { get; set; } = null!;
    public PagedResult<Reply> Replies { get; set; } = null!;
    public CreateReplyViewModel NewReply { get; set; } = new();
}
```

`Models/Forum/CreateReplyViewModel.cs`:
```csharp
using System.ComponentModel.DataAnnotations;

namespace MvcForum.Models.Forum;

public class CreateReplyViewModel
{
    [Required]
    [MaxLength(5000)]
    public string Body { get; set; } = string.Empty;
}
```

- [ ] **Step 2: Create PostController**

`Controllers/PostController.cs`:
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

    [HttpGet("categories/{slug}")]
    public async Task<IActionResult> Index(string slug, int page = 1)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Slug == slug);
        if (category is null) return NotFound();

        var posts = await _postService.GetPostsByCategoryAsync(category.Id, page, pageSize: 20);
        return View(new CategoryPostsViewModel { Category = category, Posts = posts });
    }

    [HttpGet("categories/{slug}/posts/new")]
    [Authorize(Policy = "CreatorOrAbove")]
    public async Task<IActionResult> Create(string slug)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Slug == slug);
        if (category is null) return NotFound();

        ViewBag.CategorySlug = slug;
        ViewBag.CategoryName = category.Name;
        return View(new CreatePostViewModel());
    }

    [HttpPost("categories/{slug}/posts")]
    [Authorize(Policy = "CreatorOrAbove")]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string slug, CreatePostViewModel model)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Slug == slug);
        if (category is null) return NotFound();

        ViewBag.CategorySlug = slug;
        ViewBag.CategoryName = category.Name;

        if (!ModelState.IsValid) return View(model);

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _postService.CreatePostAsync(userId, category.Id, model.Title, model.Body);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        return Redirect($"/categories/{slug}");
    }

    [HttpGet("posts/{id:guid}")]
    public async Task<IActionResult> Show(Guid id, int page = 1)
    {
        var post = await _postService.GetPostAsync(id);
        if (post is null) return NotFound();

        var replies = await _replyService.GetRepliesByPostAsync(id, page, pageSize: 20);
        return View(new PostShowViewModel { Post = post, Replies = replies });
    }

    [HttpGet("posts/{id:guid}/edit")]
    [Authorize]
    public async Task<IActionResult> Edit(Guid id)
    {
        var post = await _postService.GetPostAsync(id);
        if (post is null) return NotFound();

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        if (post.AuthorId != userId) return Forbid();

        ViewBag.PostId = id;
        return View(new EditPostViewModel { Body = post.Body });
    }

    [HttpPost("posts/{id:guid}/edit")]
    [Authorize]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, EditPostViewModel model)
    {
        ViewBag.PostId = id;
        if (!ModelState.IsValid) return View(model);

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _postService.EditPostAsync(userId, id, model.Body);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        return Redirect($"/posts/{id}");
    }
}
```

- [ ] **Step 3: Create Views/Post/Index.cshtml**

```cshtml
@using MvcForum.Models.Forum
@model CategoryPostsViewModel
@{
    ViewData["Title"] = Model.Category.Name;
}

<div class="d-flex justify-content-between align-items-center mb-4">
    <h2>@Model.Category.Name</h2>
    @if (User.Identity?.IsAuthenticated == true)
    {
        <a href="/categories/@Model.Category.Slug/posts/new" class="btn btn-primary">New Post</a>
    }
</div>

@if (!Model.Posts.Items.Any())
{
    <p class="text-muted">No posts yet. Be the first!</p>
}
else
{
    <div class="list-group mb-4">
        @foreach (var post in Model.Posts.Items)
        {
            <a href="/posts/@post.Id" class="list-group-item list-group-item-action">
                <div class="d-flex justify-content-between">
                    <h5 class="mb-1">@post.Title</h5>
                    <small class="text-muted">@post.LastActivityAt.ToString("MMM d, yyyy")</small>
                </div>
                <small class="text-muted">by @post.Author.Email</small>
            </a>
        }
    </div>

    @if (Model.Posts.TotalPages > 1)
    {
        <nav>
            <ul class="pagination">
                @if (Model.Posts.HasPreviousPage)
                {
                    <li class="page-item">
                        <a class="page-link" href="/categories/@Model.Category.Slug?page=@(Model.Posts.Page - 1)">Previous</a>
                    </li>
                }
                @for (int i = 1; i <= Model.Posts.TotalPages; i++)
                {
                    <li class="page-item @(i == Model.Posts.Page ? "active" : "")">
                        <a class="page-link" href="/categories/@Model.Category.Slug?page=@i">@i</a>
                    </li>
                }
                @if (Model.Posts.HasNextPage)
                {
                    <li class="page-item">
                        <a class="page-link" href="/categories/@Model.Category.Slug?page=@(Model.Posts.Page + 1)">Next</a>
                    </li>
                }
            </ul>
        </nav>
    }
}

<a href="/categories" class="text-muted small">← All categories</a>
```

- [ ] **Step 4: Create Views/Post/Create.cshtml**

```cshtml
@using MvcForum.Models.Forum
@model CreatePostViewModel
@{
    ViewData["Title"] = "New Post";
    var slug = ViewBag.CategorySlug as string;
    var categoryName = ViewBag.CategoryName as string;
}

<h2 class="mb-4">New post in @categoryName</h2>

<div class="row">
    <div class="col-md-8">
        <form action="/categories/@slug/posts" method="post">
            @Html.AntiForgeryToken()
            <div asp-validation-summary="ModelOnly" class="text-danger mb-3"></div>
            <div class="mb-3">
                <label asp-for="Title" class="form-label">Title</label>
                <input asp-for="Title" class="form-control" placeholder="Post title" />
                <span asp-validation-for="Title" class="text-danger small"></span>
            </div>
            <div class="mb-3">
                <label asp-for="Body" class="form-label">Body <span class="text-muted small">(max 5000 characters)</span></label>
                <textarea asp-for="Body" class="form-control" rows="10" placeholder="Write your post..."></textarea>
                <span asp-validation-for="Body" class="text-danger small"></span>
            </div>
            <button type="submit" class="btn btn-primary">Post</button>
            <a href="/categories/@slug" class="btn btn-outline-secondary ms-2">Cancel</a>
        </form>
    </div>
</div>

@section Scripts {
    @{await Html.RenderPartialAsync("_ValidationScriptsPartial");}
}
```

- [ ] **Step 5: Create Views/Post/Show.cshtml**

```cshtml
@using MvcForum.Models.Forum
@model PostShowViewModel
@{
    ViewData["Title"] = Model.Post.Title;
    var currentUserId = User.FindFirst("sub")?.Value;
    var isAuthor = currentUserId == Model.Post.AuthorId.ToString();
    var canEdit = isAuthor && (DateTime.UtcNow - Model.Post.CreatedAt).TotalMinutes <= 30;
}

<div class="mb-4">
    <div class="d-flex justify-content-between align-items-start">
        <div>
            <h2>@Model.Post.Title</h2>
            <small class="text-muted">
                by @Model.Post.Author.Email &middot; @Model.Post.CreatedAt.ToString("MMM d, yyyy HH:mm")
                &middot; <a href="/categories/@Model.Post.Category.Slug">@Model.Post.Category.Name</a>
            </small>
        </div>
        @if (canEdit)
        {
            <a href="/posts/@Model.Post.Id/edit" class="btn btn-sm btn-outline-secondary">Edit</a>
        }
    </div>
    <hr />
    <p class="mt-3" style="white-space: pre-wrap">@Model.Post.Body</p>
</div>

<h4 class="mb-3">Replies (@Model.Replies.TotalCount)</h4>

@if (User.Identity?.IsAuthenticated == true)
{
    <div class="card mb-4">
        <div class="card-body">
            <form asp-controller="Reply" asp-action="Create" asp-route-postId="@Model.Post.Id" method="post">
                <div asp-validation-summary="ModelOnly" class="text-danger mb-2"></div>
                <div class="mb-2">
                    <textarea asp-for="NewReply.Body" class="form-control" rows="4" placeholder="Write a reply... (max 5000 characters)"></textarea>
                    <span asp-validation-for="NewReply.Body" class="text-danger small"></span>
                </div>
                <button type="submit" class="btn btn-primary btn-sm">Reply</button>
            </form>
        </div>
    </div>
}

@foreach (var reply in Model.Replies.Items)
{
    var isReplyAuthor = currentUserId == reply.AuthorId.ToString();
    var canEditReply = isReplyAuthor && (DateTime.UtcNow - reply.CreatedAt).TotalMinutes <= 30;

    <div class="card mb-3">
        <div class="card-body">
            <div class="d-flex justify-content-between">
                <small class="text-muted">@reply.Author.Email &middot; @reply.CreatedAt.ToString("MMM d, yyyy HH:mm")</small>
                @if (canEditReply)
                {
                    <a href="/replies/@reply.Id/edit" class="btn btn-sm btn-outline-secondary">Edit</a>
                }
            </div>
            <p class="mt-2 mb-0" style="white-space: pre-wrap">@reply.Body</p>
        </div>
    </div>
}

@if (Model.Replies.TotalPages > 1)
{
    <nav class="mt-3">
        <ul class="pagination">
            @if (Model.Replies.HasPreviousPage)
            {
                <li class="page-item">
                    <a class="page-link" href="/posts/@Model.Post.Id?page=@(Model.Replies.Page - 1)">Previous</a>
                </li>
            }
            @for (int i = 1; i <= Model.Replies.TotalPages; i++)
            {
                <li class="page-item @(i == Model.Replies.Page ? "active" : "")">
                    <a class="page-link" href="/posts/@Model.Post.Id?page=@i">@i</a>
                </li>
            }
            @if (Model.Replies.HasNextPage)
            {
                <li class="page-item">
                    <a class="page-link" href="/posts/@Model.Post.Id?page=@(Model.Replies.Page + 1)">Next</a>
                </li>
            }
        </ul>
    </nav>
}

@section Scripts {
    @{await Html.RenderPartialAsync("_ValidationScriptsPartial");}
}
```

- [ ] **Step 6: Create Views/Post/Edit.cshtml**

```cshtml
@using MvcForum.Models.Forum
@model EditPostViewModel
@{
    ViewData["Title"] = "Edit Post";
    var postId = ViewBag.PostId;
}

<h2 class="mb-4">Edit post</h2>

<div class="row">
    <div class="col-md-8">
        <form asp-action="Edit" asp-route-id="@postId" method="post">
            <div asp-validation-summary="ModelOnly" class="text-danger mb-3"></div>
            <div class="mb-3">
                <label asp-for="Body" class="form-label">Body <span class="text-muted small">(max 5000 characters)</span></label>
                <textarea asp-for="Body" class="form-control" rows="10"></textarea>
                <span asp-validation-for="Body" class="text-danger small"></span>
            </div>
            <button type="submit" class="btn btn-primary">Save</button>
            <a href="/posts/@postId" class="btn btn-outline-secondary ms-2">Cancel</a>
        </form>
    </div>
</div>

@section Scripts {
    @{await Html.RenderPartialAsync("_ValidationScriptsPartial");}
}
```

- [ ] **Step 7: Verify it compiles**

```bash
dotnet build MvcForum.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 8: Commit**

```bash
git add Models/Forum/ Controllers/PostController.cs Views/Post/
git commit -m "feat: add PostController, view models, and post views"
```

---

### Task 10: ReplyController, view models, and views

**Files:**
- Create: `Models/Forum/EditReplyViewModel.cs`
- Create: `Controllers/ReplyController.cs`
- Create: `Views/Reply/Edit.cshtml`

- [ ] **Step 1: Create EditReplyViewModel**

`Models/Forum/EditReplyViewModel.cs`:
```csharp
using System.ComponentModel.DataAnnotations;

namespace MvcForum.Models.Forum;

public class EditReplyViewModel
{
    [Required]
    [MaxLength(5000)]
    public string Body { get; set; } = string.Empty;
}
```

- [ ] **Step 2: Create ReplyController**

`Controllers/ReplyController.cs`:
```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Forum;
using MvcForum.Models.Forum;

namespace MvcForum.Controllers;

[Route("")]
public class ReplyController : Controller
{
    private readonly AppDbContext _db;
    private readonly IReplyService _replyService;

    public ReplyController(AppDbContext db, IReplyService replyService)
    {
        _db = db;
        _replyService = replyService;
    }

    [HttpPost("posts/{postId:guid}/replies")]
    [Authorize(Policy = "CreatorOrAbove")]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid postId, CreateReplyViewModel model)
    {
        if (ModelState.IsValid)
        {
            var userId = Guid.Parse(User.FindFirst("sub")!.Value);
            await _replyService.CreateReplyAsync(userId, postId, model.Body);
        }

        return Redirect($"/posts/{postId}");
    }

    [HttpGet("replies/{id:guid}/edit")]
    [Authorize]
    public async Task<IActionResult> Edit(Guid id)
    {
        var reply = await _db.Replies.FindAsync(id);
        if (reply is null) return NotFound();

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        if (reply.AuthorId != userId) return Forbid();

        ViewBag.ReplyId = id;
        ViewBag.PostId = reply.PostId;
        return View(new EditReplyViewModel { Body = reply.Body });
    }

    [HttpPost("replies/{id:guid}/edit")]
    [Authorize]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, EditReplyViewModel model)
    {
        var reply = await _db.Replies.FindAsync(id);
        if (reply is null) return NotFound();

        ViewBag.ReplyId = id;
        ViewBag.PostId = reply.PostId;

        if (!ModelState.IsValid) return View(model);

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _replyService.EditReplyAsync(userId, id, model.Body);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        return Redirect($"/posts/{reply.PostId}");
    }
}
```

- [ ] **Step 3: Create Views/Reply/Edit.cshtml**

```cshtml
@using MvcForum.Models.Forum
@model EditReplyViewModel
@{
    ViewData["Title"] = "Edit Reply";
    var replyId = ViewBag.ReplyId;
    var postId = ViewBag.PostId;
}

<h2 class="mb-4">Edit reply</h2>

<div class="row">
    <div class="col-md-8">
        <form asp-action="Edit" asp-route-id="@replyId" method="post">
            <div asp-validation-summary="ModelOnly" class="text-danger mb-3"></div>
            <div class="mb-3">
                <label asp-for="Body" class="form-label">Body <span class="text-muted small">(max 5000 characters)</span></label>
                <textarea asp-for="Body" class="form-control" rows="6"></textarea>
                <span asp-validation-for="Body" class="text-danger small"></span>
            </div>
            <button type="submit" class="btn btn-primary">Save</button>
            <a href="/posts/@postId" class="btn btn-outline-secondary ms-2">Cancel</a>
        </form>
    </div>
</div>

@section Scripts {
    @{await Html.RenderPartialAsync("_ValidationScriptsPartial");}
}
```

- [ ] **Step 4: Verify it compiles and all tests pass**

```bash
dotnet build MvcForum.csproj
dotnet test tests/MvcForum.Tests/
```

Expected: Build succeeded, 55 tests pass.

- [ ] **Step 5: Commit**

```bash
git add Models/Forum/EditReplyViewModel.cs Controllers/ReplyController.cs Views/Reply/
git commit -m "feat: add ReplyController and reply edit view"
```
