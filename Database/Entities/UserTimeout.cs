namespace MvcForum.Database.Entities;

public class UserTimeout
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid IssuedById { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual User User { get; set; } = null!;

    public virtual User IssuedBy { get; set; } = null!;
}
