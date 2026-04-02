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
}
