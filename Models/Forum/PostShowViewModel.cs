using MvcForum.Database.Entities;
using MvcForum.Forum;
using MvcForum.Reactions;

namespace MvcForum.Models.Forum;

public class PostShowViewModel
{
    public Post Post { get; set; } = null!;
    public PagedResult<Reply> Replies { get; set; } = null!;
    public CreateReplyViewModel NewReply { get; set; } = new();
    public ReactionSummary PostReactions { get; set; } = ReactionSummary.Empty;
    public Dictionary<Guid, ReactionSummary> ReplyReactions { get; set; } = new();
}
