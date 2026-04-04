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
