namespace MvcForum.Database.Entities;

public class ModPermissions
{
    public Guid UserId { get; set; }

    public int MaxTimeoutHours { get; set; } = 48;

    public int MaxSoftDeleteHours { get; set; } = 48;

    public virtual User User { get; set; } = null!;
}
