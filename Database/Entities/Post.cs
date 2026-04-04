namespace MvcForum.Database.Entities;

public class Post
{
    public Guid Id { get; set; }

    public short CategoryId { get; set; }

    public Guid AuthorId { get; set; }

    public string Title { get; set; } = null!;

    public string Body { get; set; } = null!;

    public DateTime LastActivityAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Category Category { get; set; } = null!;

    public virtual User Author { get; set; } = null!;

    public virtual ICollection<Reply> Replies { get; set; } = new List<Reply>();
}
