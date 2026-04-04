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
