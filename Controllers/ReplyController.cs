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
    private readonly IPostService _postService;

    public ReplyController(AppDbContext db, IReplyService replyService, IPostService postService)
    {
        _db = db;
        _replyService = replyService;
        _postService = postService;
    }

    [HttpPost("posts/{postId:guid}/replies")]
    [Authorize(Policy = "CreatorOrAbove")]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid postId, [Bind(Prefix = "NewReply")] CreateReplyViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var post = await _postService.GetPostAsync(postId);
            if (post is null) return NotFound();

            var replies = await _replyService.GetRepliesByPostAsync(postId, page: 1, pageSize: 20);
            return View("~/Views/Post/Show.cshtml", new PostShowViewModel
            {
                Post = post,
                Replies = replies,
                NewReply = model
            });
        }

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _replyService.CreateReplyAsync(userId, postId, model.Body);

        if (!result.Success)
        {
            var post = await _postService.GetPostAsync(postId);
            if (post is null) return NotFound();

            var replies = await _replyService.GetRepliesByPostAsync(postId, page: 1, pageSize: 20);
            ModelState.AddModelError("NewReply.Body", result.Error!);
            return View("~/Views/Post/Show.cshtml", new PostShowViewModel
            {
                Post = post,
                Replies = replies,
                NewReply = model
            });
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
