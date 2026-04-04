namespace MvcForum.Auth;

public record ModActionResult(bool Success, string? Error = null)
{
    public static ModActionResult Ok() => new(true);
    public static ModActionResult Fail(string error) => new(false, error);
}
