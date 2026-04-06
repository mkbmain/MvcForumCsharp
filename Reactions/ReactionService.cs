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

        if (targetType != "post" && targetType != "reply")
            return ReactionResult.Fail("Invalid target type.");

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
