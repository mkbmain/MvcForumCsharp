namespace MvcForum.Forum;

public record ReplyResult(bool Success, string? Error = null)
{
    public static ReplyResult Ok() => new(true);
    public static ReplyResult Fail(string error) => new(false, error);
}
