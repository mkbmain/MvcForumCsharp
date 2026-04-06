namespace MvcForum.Reactions;

public interface IReactionService
{
    Task<ReactionResult> ReactAsync(Guid userId, Guid targetId, string targetType, short emojiId);
    Task<ReactionSummary> GetPostReactionsAsync(Guid postId, Guid? currentUserId);
    Task<Dictionary<Guid, ReactionSummary>> GetReplyReactionsAsync(IEnumerable<Guid> replyIds, Guid? currentUserId);
}
