using MvcForum.Database.Entities;
using MvcForum.Forum;

namespace MvcForum.Models.Forum;

public class CategoryPostsViewModel
{
    public Category Category { get; set; } = null!;
    public PagedResult<Post> Posts { get; set; } = null!;
}
