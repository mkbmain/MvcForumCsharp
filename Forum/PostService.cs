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
