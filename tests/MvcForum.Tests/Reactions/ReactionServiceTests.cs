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
}
