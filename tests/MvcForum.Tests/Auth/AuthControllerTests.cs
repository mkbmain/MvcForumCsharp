using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MvcForum.Auth;
using MvcForum.Controllers;
using MvcForum.Database;
using MvcForum.Database.Entities;
using MvcForum.Models.Auth;
using NSubstitute;

namespace MvcForum.Tests.Auth;

public class AuthControllerTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly JwtService _jwtService;
    private readonly IUserLoggedIn _userLoggedIn;
    private readonly AuthSettings _settings;
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);

        _settings = new AuthSettings
        {
            JwtSecret = "test-secret-key-that-is-at-least-32-chars-long",
            AccessTokenExpiryHours = 6,
            RefreshTokenExpiryHours = 48,
            MagicLinkExpiryMinutes = 15
        };
        _jwtService = new JwtService(Options.Create(_settings));
        _userLoggedIn = Substitute.For<IUserLoggedIn>();

        _controller = new AuthController(_db, _jwtService, _userLoggedIn, Options.Create(_settings));
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
    }

    public void Dispose() => _db.Dispose();

    // --- Login ---

    [Fact]
    public async Task Login_Get_ReturnsLoginView()
    {
        var result = _controller.Login();

        var view = Assert.IsType<ViewResult>(result);
        Assert.Null(view.ViewName);
    }

    [Fact]
    public async Task Login_Post_WithValidEmail_CreatesMagicLinkTokenAndCallsNotify()
    {
        var model = new LoginViewModel { Email = "user@example.com" };

        await _controller.Login(model);

        var token = await _db.MagicLinkTokens.FirstOrDefaultAsync();
        Assert.NotNull(token);
        await _userLoggedIn.Received(1).NotifyAsync(
            "user@example.com",
            Arg.Any<Guid>(),
            Arg.Any<DateTime>());
    }

    [Fact]
    public async Task Login_Post_WithValidEmail_CreatesUserIfNotExists()
    {
        var model = new LoginViewModel { Email = "new@example.com" };

        await _controller.Login(model);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == "new@example.com");
        Assert.NotNull(user);
    }

    [Fact]
    public async Task Login_Post_NewUser_HasCreatorRole()
    {
        var model = new LoginViewModel { Email = "new@example.com" };

        await _controller.Login(model);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == "new@example.com");
        Assert.NotNull(user);
        Assert.Equal(Role.Creator, user.Role);
    }

    [Fact]
    public async Task Login_Post_WithValidEmail_DoesNotDuplicateExistingUser()
    {
        _db.Users.Add(new User { Id = Guid.NewGuid(), Email = "existing@example.com", CreatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        await _controller.Login(new LoginViewModel { Email = "existing@example.com" });

        Assert.Equal(1, _db.Users.Count());
    }

    [Fact]
    public async Task Login_Post_WithInvalidEmail_ReturnsViewWithError()
    {
        _controller.ModelState.AddModelError("Email", "Invalid");

        var result = await _controller.Login(new LoginViewModel { Email = "bad" });

        Assert.IsType<ViewResult>(result);
    }

    [Fact]
    public async Task Login_Post_ReturnsCheckEmailView()
    {
        var result = await _controller.Login(new LoginViewModel { Email = "user@example.com" });

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("CheckEmail", view.ViewName);
    }

    // --- Verify ---

    [Fact]
    public async Task Verify_WithValidToken_IssuesAccessAndRefreshTokens()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        var magicToken = Guid.NewGuid();
        _db.MagicLinkTokens.Add(new MagicLinkToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = magicToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        _controller.ControllerContext.HttpContext.Request.Headers.Accept = "application/json";
        var result = await _controller.Verify(magicToken);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(1, _db.RefreshTokens.Count());
    }

    [Fact]
    public async Task Verify_WithBannedUser_ReturnsForbid()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "banned@example.com",
            CreatedAt = DateTime.UtcNow,
            IsBanned = true
        };
        _db.Users.Add(user);
        var magicToken = Guid.NewGuid();
        _db.MagicLinkTokens.Add(new MagicLinkToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = magicToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _controller.Verify(magicToken);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Verify_WithExpiredToken_ReturnsVerifyErrorView()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        var magicToken = Guid.NewGuid();
        _db.MagicLinkTokens.Add(new MagicLinkToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = magicToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _controller.Verify(magicToken);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("VerifyError", view.ViewName);
    }

    [Fact]
    public async Task Verify_WithUsedToken_ReturnsVerifyErrorView()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        var magicToken = Guid.NewGuid();
        _db.MagicLinkTokens.Add(new MagicLinkToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = magicToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15),
            UsedAt = DateTime.UtcNow.AddMinutes(-1),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _controller.Verify(magicToken);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("VerifyError", view.ViewName);
    }

    [Fact]
    public async Task Verify_WithUnknownToken_ReturnsVerifyErrorView()
    {
        var result = await _controller.Verify(Guid.NewGuid());

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("VerifyError", view.ViewName);
    }

    [Fact]
    public async Task Verify_MarksTokenAsUsed()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        var magicToken = Guid.NewGuid();
        _db.MagicLinkTokens.Add(new MagicLinkToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = magicToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        _controller.ControllerContext.HttpContext.Request.Headers.Accept = "application/json";
        await _controller.Verify(magicToken);

        var link = await _db.MagicLinkTokens.FirstAsync();
        Assert.NotNull(link.UsedAt);
    }

    // --- Refresh ---

    [Fact]
    public async Task Refresh_WithValidToken_ReturnsNewTokens()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        var refreshToken = Guid.NewGuid();
        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshToken,
            ExpiresAt = DateTime.UtcNow.AddHours(48),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _controller.Refresh(new RefreshRequest { RefreshToken = refreshToken.ToString() });

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task Refresh_RevokesOldToken()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        var refreshToken = Guid.NewGuid();
        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshToken,
            ExpiresAt = DateTime.UtcNow.AddHours(48),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _controller.Refresh(new RefreshRequest { RefreshToken = refreshToken.ToString() });

        var old = await _db.RefreshTokens.FirstAsync(t => t.Token == refreshToken);
        Assert.NotNull(old.RevokedAt);
    }

    [Fact]
    public async Task Refresh_WithExpiredToken_ReturnsUnauthorized()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _controller.Refresh(new RefreshRequest
        {
            RefreshToken = _db.RefreshTokens.First().Token.ToString()
        });

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Refresh_WithRevokedToken_ReturnsUnauthorized()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddHours(48),
            RevokedAt = DateTime.UtcNow.AddMinutes(-5),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _controller.Refresh(new RefreshRequest
        {
            RefreshToken = _db.RefreshTokens.First().Token.ToString()
        });

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Refresh_WithInvalidGuid_ReturnsUnauthorized()
    {
        var result = await _controller.Refresh(new RefreshRequest { RefreshToken = "not-a-guid" });

        Assert.IsType<UnauthorizedResult>(result);
    }

    // --- Logout ---

    [Fact]
    public async Task Logout_RevokesAllActiveRefreshTokens()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "user@example.com", CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        _db.RefreshTokens.AddRange(
            new RefreshToken { Id = Guid.NewGuid(), UserId = user.Id, Token = Guid.NewGuid(), ExpiresAt = DateTime.UtcNow.AddHours(48), CreatedAt = DateTime.UtcNow },
            new RefreshToken { Id = Guid.NewGuid(), UserId = user.Id, Token = Guid.NewGuid(), ExpiresAt = DateTime.UtcNow.AddHours(48), CreatedAt = DateTime.UtcNow }
        );
        await _db.SaveChangesAsync();

        var claims = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(new[]
            {
                new System.Security.Claims.Claim("sub", user.Id.ToString())
            }));
        _controller.ControllerContext.HttpContext.User = claims;

        await _controller.Logout();

        var tokens = await _db.RefreshTokens.ToListAsync();
        Assert.All(tokens, t => Assert.NotNull(t.RevokedAt));
    }

    [Fact]
    public async Task Logout_WithNoUser_ReturnsRedirectWithoutError()
    {
        var result = await _controller.Logout();

        Assert.IsType<RedirectResult>(result);
    }
}
