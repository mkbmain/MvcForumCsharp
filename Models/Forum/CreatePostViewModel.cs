using System.ComponentModel.DataAnnotations;

namespace MvcForum.Models.Forum;

public class CreatePostViewModel
{
    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(5000)]
    public string Body { get; set; } = string.Empty;
}
