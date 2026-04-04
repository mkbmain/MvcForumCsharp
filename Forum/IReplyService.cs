using MvcForum.Database.Entities;

namespace MvcForum.Forum;

public interface IReplyService
{
    Task<ReplyResult> CreateReplyAsync(Guid authorId, Guid postId, string body);
    Task<ReplyResult> EditReplyAsync(Guid authorId, Guid replyId, string body);
    Task<PagedResult<Reply>> GetRepliesByPostAsync(Guid postId, int page, int pageSize);
}
