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
        Assert.Equal("Invalid emoji.", result.Error);
        Assert.Equal(0, await _db.PostReactions.CountAsync());
    }

    [Fact]
    public async Task ReactAsync_InvalidTargetType_Fails()
    {
        var emoji = await AddEmojiAsync(1, "👍", "thumbs_up", 1);
        var user = await AddUserAsync();
        var post = await AddPostAsync(user.Id);

        var result = await _service.ReactAsync(user.Id, post.Id, "invalid", emoji.Id);

        Assert.False(result.Success);
        Assert.Equal("Invalid target type.", result.Error);
        Assert.Equal(0, await _db.PostReactions.CountAsync());
        Assert.Equal(0, await _db.ReplyReactions.CountAsync());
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
}
