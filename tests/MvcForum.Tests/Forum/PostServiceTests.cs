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
