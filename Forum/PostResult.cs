namespace MvcForum.Forum;

public record PostResult(bool Success, string? Error = null)
{
    public static PostResult Ok() => new(true);
    public static PostResult Fail(string error) => new(false, error);
}
