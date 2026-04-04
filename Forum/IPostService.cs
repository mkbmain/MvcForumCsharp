using MvcForum.Database.Entities;

namespace MvcForum.Forum;

public interface IPostService
{
    Task<PostResult> CreatePostAsync(Guid authorId, short categoryId, string title, string body);
    Task<PostResult> EditPostAsync(Guid authorId, Guid postId, string body);
    Task<PagedResult<Post>> GetPostsByCategoryAsync(short categoryId, int page, int pageSize);
    Task<Post?> GetPostAsync(Guid postId);
}
