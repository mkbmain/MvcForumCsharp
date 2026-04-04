using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using MvcForum.Database;

namespace MvcForum.Auth;

public class TimeoutCheckFilter : IAsyncActionFilter
{
    private readonly AppDbContext _db;

    public TimeoutCheckFilter(AppDbContext db)
    {
        _db = db;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var userIdString = context.HttpContext.User.FindFirst("sub")?.Value;

        if (!Guid.TryParse(userIdString, out var userId))
        {
            await next();
            return;
        }

        var isTimedOut = await _db.UserTimeouts
            .AnyAsync(t => t.UserId == userId && t.ExpiresAt > DateTime.UtcNow);

        if (isTimedOut)
        {
            var timeout = await _db.UserTimeouts
                .Where(t => t.UserId == userId && t.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(t => t.ExpiresAt)
                .FirstAsync();

            var remaining = timeout.ExpiresAt - DateTime.UtcNow;

            context.Result = new ObjectResult(new
            {
                error = "You are timed out and cannot perform this action.",
                expiresAt = timeout.ExpiresAt,
                timeRemainingSeconds = (int)remaining.TotalSeconds
            })
            {
                StatusCode = 403
            };
            return;
        }

        await next();
    }
}
