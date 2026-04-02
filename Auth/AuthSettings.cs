namespace MvcForum.Auth;

public class AuthSettings
{
    public string JwtSecret { get; set; } = string.Empty;
    public int AccessTokenExpiryHours { get; set; } = 6;
    public int RefreshTokenExpiryHours { get; set; } = 48;
    public int MagicLinkExpiryMinutes { get; set; } = 15;
}
