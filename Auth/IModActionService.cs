namespace MvcForum.Auth;

public interface IModActionService
{
    Task<ModActionResult> TimeoutUserAsync(Guid actorId, Guid targetUserId, int durationHours);
    Task<ModActionResult> BanUserAsync(Guid actorId, Guid targetUserId);
}
