using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using MvcForum.Controllers;
using MvcForum.Database;
using MvcForum.Database.Entities;
using MvcForum.Reactions;
using NSubstitute;

namespace MvcForum.Tests.Reactions;

public class ReactionsControllerTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly IReactionService _reactionService;
    private readonly ReactionsController _controller;
    private readonly Guid _userId;

    public ReactionsControllerTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _reactionService = Substitute.For<IReactionService>();
        _controller = new ReactionsController(_db, _reactionService);

        _userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim("sub", _userId.ToString()),
            new Claim("role", "Creator")
        };
        var identity = new ClaimsIdentity(claims, "Bearer");

        var tempData = new TempDataDictionary(
            new DefaultHttpContext(),
            Substitute.For<ITempDataProvider>());

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        _controller.TempData = tempData;
    }

    public void Dispose() => _db.Dispose();

    // ── ReactToPost ───────────────────────────────────────────────────────────

    [Fact]
    public async Task ReactToPost_ValidEmoji_CallsServiceAndRedirects()
    {
        var postId = Guid.NewGuid();
        _reactionService.ReactAsync(_userId, postId, "post", 1)
            .Returns(ReactionResult.Ok());

        var result = await _controller.ReactToPost(postId, 1);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal($"/posts/{postId}", redirect.Url);
        await _reactionService.Received(1).ReactAsync(_userId, postId, "post", 1);
    }

    [Fact]
    public async Task ReactToPost_InvalidEmoji_SetsTempDataErrorAndRedirects()
    {
        var postId = Guid.NewGuid();
        _reactionService.ReactAsync(_userId, postId, "post", 99)
            .Returns(ReactionResult.Fail("Invalid emoji."));

        var result = await _controller.ReactToPost(postId, 99);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal($"/posts/{postId}", redirect.Url);
        Assert.Equal("Invalid emoji.", _controller.TempData["Error"]);
    }

    // ── ReactToReply ──────────────────────────────────────────────────────────

    [Fact]
    public async Task ReactToReply_ValidEmoji_CallsServiceAndRedirectsToPost()
    {
        var postId = Guid.NewGuid();
        var replyId = Guid.NewGuid();
        _db.Replies.Add(new Reply
        {
            Id = replyId,
            PostId = postId,
            AuthorId = _userId,
            Body = "Reply body",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        _reactionService.ReactAsync(_userId, replyId, "reply", 1)
            .Returns(ReactionResult.Ok());

        var result = await _controller.ReactToReply(replyId, 1);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal($"/posts/{postId}", redirect.Url);
        await _reactionService.Received(1).ReactAsync(_userId, replyId, "reply", 1);
    }

    [Fact]
    public async Task ReactToReply_InvalidEmoji_SetsTempDataErrorAndRedirects()
    {
        var postId = Guid.NewGuid();
        var replyId = Guid.NewGuid();
        _db.Replies.Add(new Reply
        {
            Id = replyId,
            PostId = postId,
            AuthorId = _userId,
            Body = "Reply body",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        _reactionService.ReactAsync(_userId, replyId, "reply", 99)
            .Returns(ReactionResult.Fail("Invalid emoji."));

        var result = await _controller.ReactToReply(replyId, 99);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal($"/posts/{postId}", redirect.Url);
        Assert.Equal("Invalid emoji.", _controller.TempData["Error"]);
    }

    [Fact]
    public async Task ReactToReply_ReplyNotFound_ReturnsNotFound()
    {
        var result = await _controller.ReactToReply(Guid.NewGuid(), 1);

        Assert.IsType<NotFoundResult>(result);
    }
}
