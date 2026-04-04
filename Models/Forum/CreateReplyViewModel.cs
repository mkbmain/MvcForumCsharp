using System.ComponentModel.DataAnnotations;

namespace MvcForum.Models.Forum;

public class CreateReplyViewModel
{
    [Required]
    [MaxLength(5000)]
    public string Body { get; set; } = string.Empty;
}
