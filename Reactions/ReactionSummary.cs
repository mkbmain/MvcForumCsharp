namespace MvcForum.Reactions;

public record ReactionSummary(IReadOnlyList<ReactionGroup> Groups, short? CurrentUserEmojiId)
{
    public static ReactionSummary Empty => new([], null);
}
