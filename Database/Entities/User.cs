using System;
using System.Collections.Generic;

namespace MvcForum.Database.Entities;

public partial class User
{
    public Guid Id { get; set; }

    public string Email { get; set; } = null!;

    public Role Role { get; set; } = Role.Creator;

    public bool IsBanned { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<MagicLinkToken> MagicLinkTokens { get; set; } = new List<MagicLinkToken>();

    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    public virtual ModPermissions? ModPermissions { get; set; }

    public virtual ICollection<UserTimeout> IssuedTimeouts { get; set; } = new List<UserTimeout>();

    public virtual ICollection<UserTimeout> ReceivedTimeouts { get; set; } = new List<UserTimeout>();

    public virtual ICollection<Post> Posts { get; set; } = new List<Post>();

    public virtual ICollection<Reply> Replies { get; set; } = new List<Reply>();
}
