namespace MvcForum.Database.Entities;

public class PostReaction
{
    public Guid Id { get; set; }

    public Guid PostId { get; set; }

    public Guid UserId { get; set; }

    public short EmojiId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Post Post { get; set; } = null!;

    public virtual User User { get; set; } = null!;

    public virtual Emoji Emoji { get; set; } = null!;
}
