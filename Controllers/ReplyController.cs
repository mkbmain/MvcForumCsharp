using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Forum;
using MvcForum.Models.Forum;

namespace MvcForum.Controllers;

[Route("")]
public class ReplyController : Controller
{
    private readonly AppDbContext _db;
    private readonly IReplyService _replyService;

    public ReplyController(AppDbContext db, IReplyService replyService)
    {
        _db = db;
        _replyService = replyService;
    }

    [HttpPost("posts/{postId:guid}/replies")]
    [Authorize(Policy = "CreatorOrAbove")]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid postId, CreateReplyViewModel model)
    {
        if (ModelState.IsValid)
        {
            var userId = Guid.Parse(User.FindFirst("sub")!.Value);
            await _replyService.CreateReplyAsync(userId, postId, model.Body);
        }

        return Redirect($"/posts/{postId}");
    }

    [HttpGet("replies/{id:guid}/edit")]
    [Authorize]
    public async Task<IActionResult> Edit(Guid id)
    {
        var reply = await _db.Replies.FindAsync(id);
        if (reply is null) return NotFound();

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        if (reply.AuthorId != userId) return Forbid();

        ViewBag.ReplyId = id;
        ViewBag.PostId = reply.PostId;
        return View(new EditReplyViewModel { Body = reply.Body });
    }

    [HttpPost("replies/{id:guid}/edit")]
    [Authorize]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, EditReplyViewModel model)
    {
        var reply = await _db.Replies.FindAsync(id);
        if (reply is null) return NotFound();

        ViewBag.ReplyId = id;
        ViewBag.PostId = reply.PostId;

        if (!ModelState.IsValid) return View(model);

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _replyService.EditReplyAsync(userId, id, model.Body);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        return Redirect($"/posts/{reply.PostId}");
    }
}
