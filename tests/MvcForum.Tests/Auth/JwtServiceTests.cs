using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using MvcForum.Auth;

namespace MvcForum.Tests.Auth;

public class JwtServiceTests
{
    private static JwtService BuildService(int accessExpiryHours = 6) =>
        new(Options.Create(new AuthSettings
        {
            JwtSecret = "test-secret-key-that-is-at-least-32-chars-long",
            AccessTokenExpiryHours = accessExpiryHours,
            RefreshTokenExpiryHours = 48,
            MagicLinkExpiryMinutes = 15
        }));

    [Fact]
    public void GenerateAccessToken_ReturnsWellFormedJwt()
    {
        var service = BuildService();
        var userId = Guid.NewGuid();

        var token = service.GenerateAccessToken(userId, "test@example.com");

        var handler = new JwtSecurityTokenHandler();
        Assert.True(handler.CanReadToken(token));
        var parsed = handler.ReadJwtToken(token);
        Assert.Equal(userId.ToString(), parsed.Subject);
        Assert.Equal("test@example.com", parsed.Claims.First(c => c.Type == JwtRegisteredClaimNames.Email).Value);
    }

    [Fact]
    public void GenerateAccessToken_ExpiryMatchesConfig()
    {
        var service = BuildService(accessExpiryHours: 3);
        var before = DateTime.UtcNow;

        var token = service.GenerateAccessToken(Guid.NewGuid(), "a@b.com");

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.True(parsed.ValidTo >= before.AddHours(3).AddSeconds(-5));
        Assert.True(parsed.ValidTo <= before.AddHours(3).AddSeconds(5));
    }

    [Fact]
    public void ValidateToken_WithValidToken_ReturnsPrincipalWithClaims()
    {
        var service = BuildService();
        var userId = Guid.NewGuid();
        var token = service.GenerateAccessToken(userId, "user@example.com");

        var principal = service.ValidateToken(token);

        Assert.NotNull(principal);
        var sub = principal.FindFirst("sub")?.Value;
        Assert.Equal(userId.ToString(), sub);
    }

    [Fact]
    public void ValidateToken_WithTamperedToken_ReturnsNull()
    {
        var service = BuildService();
        var token = service.GenerateAccessToken(Guid.NewGuid(), "a@b.com");
        var tampered = token[..^5] + "XXXXX";

        var principal = service.ValidateToken(tampered);

        Assert.Null(principal);
    }

    [Fact]
    public void ValidateToken_WithTokenSignedByDifferentKey_ReturnsNull()
    {
        var service1 = new JwtService(Options.Create(new AuthSettings
        {
            JwtSecret = "first-secret-key-that-is-at-least-32-chars!",
            AccessTokenExpiryHours = 6
        }));
        var service2 = new JwtService(Options.Create(new AuthSettings
        {
            JwtSecret = "second-secret-key-that-is-at-least-32-chars",
            AccessTokenExpiryHours = 6
        }));
        var token = service1.GenerateAccessToken(Guid.NewGuid(), "a@b.com");

        var principal = service2.ValidateToken(token);

        Assert.Null(principal);
    }
}
