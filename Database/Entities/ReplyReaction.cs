namespace MvcForum.Database.Entities;

public class ReplyReaction
{
    public Guid Id { get; set; }

    public Guid ReplyId { get; set; }

    public Guid UserId { get; set; }

    public short EmojiId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Reply Reply { get; set; } = null!;

    public virtual User User { get; set; } = null!;

    public virtual Emoji Emoji { get; set; } = null!;
}
