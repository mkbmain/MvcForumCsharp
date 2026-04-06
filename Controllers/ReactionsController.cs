using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MvcForum.Database;
using MvcForum.Reactions;

namespace MvcForum.Controllers;

[Route("")]
public class ReactionsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IReactionService _reactionService;

    public ReactionsController(AppDbContext db, IReactionService reactionService)
    {
        _db = db;
        _reactionService = reactionService;
    }

    [HttpPost("posts/{id:guid}/reactions")]
    [Authorize(Policy = "CreatorOrAbove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReactToPost(Guid id, short emojiId)
    {
        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _reactionService.ReactAsync(userId, id, "post", emojiId);

        if (!result.Success)
            TempData["Error"] = result.Error;

        return Redirect($"/posts/{id}");
    }

    [HttpPost("replies/{id:guid}/reactions")]
    [Authorize(Policy = "CreatorOrAbove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReactToReply(Guid id, short emojiId)
    {
        var reply = await _db.Replies.FindAsync(id);
        if (reply is null) return NotFound();

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _reactionService.ReactAsync(userId, id, "reply", emojiId);

        if (!result.Success)
            TempData["Error"] = result.Error;

        return Redirect($"/posts/{reply.PostId}");
    }
}
