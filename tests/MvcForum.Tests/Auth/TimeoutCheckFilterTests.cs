using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Database.Entities;
using System.Security.Claims;

namespace MvcForum.Tests.Auth;

public class TimeoutCheckFilterTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly TimeoutCheckFilter _filter;

    public TimeoutCheckFilterTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _filter = new TimeoutCheckFilter(_db);
    }

    public void Dispose() => _db.Dispose();

    private ActionExecutingContext MakeContext(Guid? userId = null)
    {
        var httpContext = new DefaultHttpContext();

        if (userId.HasValue)
        {
            var identity = new ClaimsIdentity(new[]
            {
                new Claim("sub", userId.Value.ToString())
            }, "jwt");
            httpContext.User = new ClaimsPrincipal(identity);
        }

        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor());

        return new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            new object());
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenUserNotAuthenticated_CallsNext()
    {
        var context = MakeContext(userId: null);
        var nextCalled = false;
        ActionExecutionDelegate next = () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(
                context, new List<IFilterMetadata>(), new object()));
        };

        await _filter.OnActionExecutionAsync(context, next);

        Assert.True(nextCalled);
        Assert.Null(context.Result);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenUserNotTimedOut_CallsNext()
    {
        var userId = Guid.NewGuid();
        var context = MakeContext(userId);
        var nextCalled = false;
        ActionExecutionDelegate next = () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(
                context, new List<IFilterMetadata>(), new object()));
        };

        await _filter.OnActionExecutionAsync(context, next);

        Assert.True(nextCalled);
        Assert.Null(context.Result);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenUserTimedOut_SetsForbidResult()
    {
        var userId = Guid.NewGuid();
        var issuerId = Guid.NewGuid();
        _db.UserTimeouts.Add(new UserTimeout
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            IssuedById = issuerId,
            ExpiresAt = DateTime.UtcNow.AddHours(24),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var context = MakeContext(userId);
        var nextCalled = false;
        ActionExecutionDelegate next = () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(
                context, new List<IFilterMetadata>(), new object()));
        };

        await _filter.OnActionExecutionAsync(context, next);

        Assert.False(nextCalled);
        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(403, result.StatusCode);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenTimeoutExpired_CallsNext()
    {
        var userId = Guid.NewGuid();
        var issuerId = Guid.NewGuid();
        _db.UserTimeouts.Add(new UserTimeout
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            IssuedById = issuerId,
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var context = MakeContext(userId);
        var nextCalled = false;
        ActionExecutionDelegate next = () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(
                context, new List<IFilterMetadata>(), new object()));
        };

        await _filter.OnActionExecutionAsync(context, next);

        Assert.True(nextCalled);
        Assert.Null(context.Result);
    }
}
