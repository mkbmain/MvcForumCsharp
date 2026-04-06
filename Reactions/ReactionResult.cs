namespace MvcForum.Reactions;

public record ReactionResult(bool Success, string? Error = null)
{
    public static ReactionResult Ok() => new(true);
    public static ReactionResult Fail(string error) => new(false, error);
}
