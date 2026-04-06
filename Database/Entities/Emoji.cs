namespace MvcForum.Database.Entities;

public class Emoji
{
    public short Id { get; set; }

    public string Character { get; set; } = null!;

    public string Name { get; set; } = null!;

    public short SortOrder { get; set; }
}
