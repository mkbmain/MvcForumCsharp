using System;
using System.Collections.Generic;

namespace MvcForum.Database.Entities;

public partial class User
{
    public Guid Id { get; set; }

    public string Email { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<MagicLinkToken> MagicLinkTokens { get; set; } = new List<MagicLinkToken>();

    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
