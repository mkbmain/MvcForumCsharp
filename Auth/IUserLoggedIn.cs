namespace MvcForum.Auth;

public interface IUserLoggedIn
{
    Task NotifyAsync(string email, Guid sessionId, DateTime expiry);
}
