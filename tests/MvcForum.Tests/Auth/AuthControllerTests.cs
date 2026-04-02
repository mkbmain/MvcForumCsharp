using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MvcForum.Auth;
using MvcForum.Controllers;
using MvcForum.Database;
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
        Assert.Null(view.ViewName); // default view
    }

    [Fact]
    public async Task Login_Post_WithValidEmail_CreatesMagicLinkTokenAndCallsNotify()
    {
        var model = new LoginViewModel { Email = "user@example.com" };

        var result = await _controller.Login(model);

        // Token was stored
        var token = await _db.MagicLinkTokens.Include(t => t.User).SingleAsync();
        Assert.Equal("user@example.com", token.User.Email);
        Assert.True(token.ExpiresAt > DateTime.UtcNow);
        Assert.Null(token.UsedAt);

        // IUserLoggedIn was called
        await _userLoggedIn.Received(1).NotifyAsync(
            "user@example.com",
            token.Token,
            token.ExpiresAt
        );

        // Shows CheckEmail view
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("CheckEmail", view.ViewName);
    }

    [Fact]
    public async Task Login_Post_CalledTwiceWithSameEmail_CreatesOneUser()
    {
        var model = new LoginViewModel { Email = "user@example.com" };

        await _controller.Login(model);
        await _controller.Login(model);

        Assert.Equal(1, await _db.Users.CountAsync());
        Assert.Equal(2, await _db.MagicLinkTokens.CountAsync());
    }

    [Fact]
    public async Task Login_Post_WithInvalidEmail_ReturnsViewWithError()
    {
        var model = new LoginViewModel { Email = "not-an-email" };
        _controller.ModelState.AddModelError("Email", "Enter a valid email address");

        var result = await _controller.Login(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Null(view.ViewName);
        await _userLoggedIn.DidNotReceive().NotifyAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<DateTime>());
    }

    // --- Verify ---

    private async Task<(MvcForum.Database.Entities.User user, MvcForum.Database.Entities.MagicLinkToken link)>
        SeedValidMagicLink(string email = "user@example.com", int minutesUntilExpiry = 10)
    {
        var user = new MvcForum.Database.Entities.User
        {
            Id = Guid.NewGuid(), Email = email, CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        var link = new MvcForum.Database.Entities.MagicLinkToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddMinutes(minutesUntilExpiry),
            CreatedAt = DateTime.UtcNow
        };
        _db.MagicLinkTokens.Add(link);
        await _db.SaveChangesAsync();
        return (user, link);
    }

    [Fact]
    public async Task Verify_WithValidToken_MarksTokenUsedAndSetsAccessCookie()
    {
        var (_, link) = await SeedValidMagicLink();

        var result = await _controller.Verify(link.Token);

        var refreshed = await _db.MagicLinkTokens.FindAsync(link.Id);
        Assert.NotNull(refreshed!.UsedAt);

        var cookies = _controller.Response.Headers["Set-Cookie"].ToString();
        Assert.Contains("access_token", cookies);
    }

    [Fact]
    public async Task Verify_WithValidToken_StoresRefreshToken()
    {
        var (_, link) = await SeedValidMagicLink();

        await _controller.Verify(link.Token);

        Assert.Equal(1, await _db.RefreshTokens.CountAsync());
        var rt = await _db.RefreshTokens.SingleAsync();
        Assert.True(rt.ExpiresAt > DateTime.UtcNow.AddHours(47));
        Assert.Null(rt.RevokedAt);
    }

    [Fact]
    public async Task Verify_WithExpiredToken_ReturnsVerifyErrorView()
    {
        var (_, link) = await SeedValidMagicLink(minutesUntilExpiry: -1);

        var result = await _controller.Verify(link.Token);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("VerifyError", view.ViewName);
    }

    [Fact]
    public async Task Verify_WithAlreadyUsedToken_ReturnsVerifyErrorView()
    {
        var (_, link) = await SeedValidMagicLink();
        link.UsedAt = DateTime.UtcNow.AddMinutes(-1);
        await _db.SaveChangesAsync();

        var result = await _controller.Verify(link.Token);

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
}
