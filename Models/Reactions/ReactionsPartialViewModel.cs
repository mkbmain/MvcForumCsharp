using MvcForum.Reactions;

namespace MvcForum.Models.Reactions;

public class ReactionsPartialViewModel
{
    public ReactionSummary Summary { get; set; } = ReactionSummary.Empty;
    public Guid TargetId { get; set; }
    public string TargetType { get; set; } = string.Empty;
    public Guid PostId { get; set; }
}
