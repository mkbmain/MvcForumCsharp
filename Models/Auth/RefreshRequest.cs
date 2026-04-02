using System.ComponentModel.DataAnnotations;

namespace MvcForum.Models.Auth;

public class RefreshRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}
