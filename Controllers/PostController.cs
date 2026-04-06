using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Forum;
using MvcForum.Models.Forum;
using MvcForum.Reactions;

namespace MvcForum.Controllers;

[Route("")]
public class PostController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPostService _postService;
    private readonly IReplyService _replyService;
    private readonly IReactionService _reactionService;

    public PostController(AppDbContext db, IPostService postService, IReplyService replyService, IReactionService reactionService)
    {
        _db = db;
        _postService = postService;
        _replyService = replyService;
        _reactionService = reactionService;
    }

    [HttpGet("categories/{slug}")]
    public async Task<IActionResult> Index(string slug, int page = 1)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Slug == slug);
        if (category is null) return NotFound();

        var posts = await _postService.GetPostsByCategoryAsync(category.Id, page, pageSize: 20);
        return View(new CategoryPostsViewModel { Category = category, Posts = posts });
    }

    [HttpGet("categories/{slug}/posts/new")]
    [Authorize(Policy = "CreatorOrAbove")]
    public async Task<IActionResult> Create(string slug)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Slug == slug);
        if (category is null) return NotFound();

        ViewBag.CategorySlug = slug;
        ViewBag.CategoryName = category.Name;
        return View(new CreatePostViewModel());
    }

    [HttpPost("categories/{slug}/posts")]
    [Authorize(Policy = "CreatorOrAbove")]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string slug, CreatePostViewModel model)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Slug == slug);
        if (category is null) return NotFound();

        ViewBag.CategorySlug = slug;
        ViewBag.CategoryName = category.Name;

        if (!ModelState.IsValid) return View(model);

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _postService.CreatePostAsync(userId, category.Id, model.Title, model.Body);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        return Redirect($"/categories/{slug}");
    }

    [HttpGet("posts/{id:guid}")]
    public async Task<IActionResult> Show(Guid id, int page = 1)
    {
        var post = await _postService.GetPostAsync(id);
        if (post is null) return NotFound();

        var replies = await _replyService.GetRepliesByPostAsync(id, page, pageSize: 20);

        var currentUserIdStr = User.FindFirst("sub")?.Value;
        var currentUserId = currentUserIdStr is not null ? Guid.Parse(currentUserIdStr) : (Guid?)null;

        var postReactions = await _reactionService.GetPostReactionsAsync(id, currentUserId);
        var replyReactions = await _reactionService.GetReplyReactionsAsync(
            replies.Items.Select(r => r.Id), currentUserId);

        return View(new PostShowViewModel
        {
            Post = post,
            Replies = replies,
            PostReactions = postReactions,
            ReplyReactions = replyReactions
        });
    }

    [HttpGet("posts/{id:guid}/edit")]
    [Authorize]
    public async Task<IActionResult> Edit(Guid id)
    {
        var post = await _postService.GetPostAsync(id);
        if (post is null) return NotFound();

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        if (post.AuthorId != userId) return Forbid();

        ViewBag.PostId = id;
        return View(new EditPostViewModel { Body = post.Body });
    }

    [HttpPost("posts/{id:guid}/edit")]
    [Authorize]
    [TypeFilter(typeof(TimeoutCheckFilter))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, EditPostViewModel model)
    {
        ViewBag.PostId = id;
        if (!ModelState.IsValid) return View(model);

        var userId = Guid.Parse(User.FindFirst("sub")!.Value);
        var result = await _postService.EditPostAsync(userId, id, model.Body);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        return Redirect($"/posts/{id}");
    }
}
