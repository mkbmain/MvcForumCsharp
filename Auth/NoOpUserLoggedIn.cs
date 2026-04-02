namespace MvcForum.Auth;

public class NoOpUserLoggedIn : IUserLoggedIn
{
    public Task NotifyAsync(string email, Guid sessionId, DateTime expiry)
        => Task.CompletedTask;
}
