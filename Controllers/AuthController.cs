using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Database.Entities;
using MvcForum.Models.Auth;

namespace MvcForum.Controllers;

[Route("auth")]
public class AuthController : Controller
{
    private readonly AppDbContext _db;
    private readonly JwtService _jwtService;
    private readonly IUserLoggedIn _userLoggedIn;
    private readonly AuthSettings _settings;

    public AuthController(
        AppDbContext db,
        JwtService jwtService,
        IUserLoggedIn userLoggedIn,
        IOptions<AuthSettings> settings)
    {
        _db = db;
        _jwtService = jwtService;
        _userLoggedIn = userLoggedIn;
        _settings = settings.Value;
    }

    [HttpGet("login")]
    public IActionResult Login() => View();

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == model.Email);
        if (user is null)
        {
            user = new User
            {
                Id = Guid.NewGuid(),
                Email = model.Email,
                Role = Role.Creator,
                CreatedAt = DateTime.UtcNow
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync();
        }

        var token = Guid.NewGuid();
        var expiry = DateTime.UtcNow.AddMinutes(_settings.MagicLinkExpiryMinutes);

        _db.MagicLinkTokens.Add(new MagicLinkToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = token,
            ExpiresAt = expiry,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _userLoggedIn.NotifyAsync(model.Email, token, expiry);

        return View("CheckEmail");
    }

    [HttpGet("verify")]
    public async Task<IActionResult> Verify(Guid token)
    {
        var magicLink = await _db.MagicLinkTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t =>
                t.Token == token &&
                t.UsedAt == null &&
                t.ExpiresAt > DateTime.UtcNow);

        if (magicLink is null) return View("VerifyError");

        if (magicLink.User.IsBanned) return Forbid();

        magicLink.UsedAt = DateTime.UtcNow;

        var accessToken = _jwtService.GenerateAccessToken(magicLink.User);

        var refreshTokenValue = Guid.NewGuid();
        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = magicLink.UserId,
            Token = refreshTokenValue,
            ExpiresAt = DateTime.UtcNow.AddHours(_settings.RefreshTokenExpiryHours),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        if (Request.Headers.Accept.ToString().Contains("application/json"))
        {
            return Ok(new
            {
                access_token = accessToken,
                refresh_token = refreshTokenValue.ToString(),
                expires_in = _settings.AccessTokenExpiryHours * 3600
            });
        }

        Response.Cookies.Append("access_token", accessToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddHours(_settings.AccessTokenExpiryHours)
        });

        return Redirect("/");
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request)
    {
        if (request is null) return Unauthorized();
        if (!Guid.TryParse(request.RefreshToken, out var tokenGuid))
            return Unauthorized();

        var refreshToken = await _db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t =>
                t.Token == tokenGuid &&
                t.RevokedAt == null &&
                t.ExpiresAt > DateTime.UtcNow);

        if (refreshToken is null) return Unauthorized();

        refreshToken.RevokedAt = DateTime.UtcNow;

        var newAccessToken = _jwtService.GenerateAccessToken(refreshToken.User);
        var newRefreshTokenValue = Guid.NewGuid();

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = refreshToken.UserId,
            Token = newRefreshTokenValue,
            ExpiresAt = DateTime.UtcNow.AddHours(_settings.RefreshTokenExpiryHours),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        if (Request.Cookies.ContainsKey("access_token"))
        {
            Response.Cookies.Append("access_token", newAccessToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddHours(_settings.AccessTokenExpiryHours)
            });
        }

        return Ok(new
        {
            access_token = newAccessToken,
            refresh_token = newRefreshTokenValue.ToString(),
            expires_in = _settings.AccessTokenExpiryHours * 3600
        });
    }

    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var userIdString = User.FindFirst("sub")?.Value;

        if (Guid.TryParse(userIdString, out var userId))
        {
            var activeTokens = await _db.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync();

            foreach (var t in activeTokens)
                t.RevokedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
        }

        Response.Cookies.Delete("access_token");

        if (Request.Headers.Accept.ToString().Contains("application/json"))
            return NoContent();

        return Redirect("/auth/login");
    }
}
