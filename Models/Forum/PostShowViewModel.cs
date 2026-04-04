using MvcForum.Database.Entities;
using MvcForum.Forum;

namespace MvcForum.Models.Forum;

public class PostShowViewModel
{
    public Post Post { get; set; } = null!;
    public PagedResult<Reply> Replies { get; set; } = null!;
    public CreateReplyViewModel NewReply { get; set; } = new();
}
