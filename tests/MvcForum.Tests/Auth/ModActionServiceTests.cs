using Microsoft.EntityFrameworkCore;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Database.Entities;

namespace MvcForum.Tests.Auth;

public class ModActionServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ModActionService _service;

    public ModActionServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _service = new ModActionService(_db);
    }

    public void Dispose() => _db.Dispose();

    private async Task<User> AddUserAsync(Role role = Role.Creator, bool isBanned = false)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{Guid.NewGuid()}@test.com",
            Role = role,
            IsBanned = isBanned,
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }

    private async Task AddModPermissionsAsync(Guid userId, int maxTimeoutHours = 48, int maxSoftDeleteHours = 48)
    {
        _db.ModPermissions.Add(new ModPermissions
        {
            UserId = userId,
            MaxTimeoutHours = maxTimeoutHours,
            MaxSoftDeleteHours = maxSoftDeleteHours
        });
        await _db.SaveChangesAsync();
    }

    // --- TimeoutUserAsync ---

    [Fact]
    public async Task TimeoutUserAsync_Mod_CanTimeoutCreator()
    {
        var mod = await AddUserAsync(Role.Mod);
        var creator = await AddUserAsync(Role.Creator);
        await AddModPermissionsAsync(mod.Id, maxTimeoutHours: 48);

        var result = await _service.TimeoutUserAsync(mod.Id, creator.Id, 24);

        Assert.True(result.Success);
        Assert.Equal(1, await _db.UserTimeouts.CountAsync());
        var timeout = await _db.UserTimeouts.FirstAsync();
        Assert.Equal(creator.Id, timeout.UserId);
        Assert.Equal(mod.Id, timeout.IssuedById);
        Assert.True(timeout.ExpiresAt > DateTime.UtcNow.AddHours(23));
    }

    [Fact]
    public async Task TimeoutUserAsync_Admin_CanTimeoutCreator()
    {
        var admin = await AddUserAsync(Role.Admin);
        var creator = await AddUserAsync(Role.Creator);

        var result = await _service.TimeoutUserAsync(admin.Id, creator.Id, 100);

        Assert.True(result.Success);
    }

    [Fact]
    public async Task TimeoutUserAsync_Mod_CannotTimeoutMod()
    {
        var mod = await AddUserAsync(Role.Mod);
        var targetMod = await AddUserAsync(Role.Mod);
        await AddModPermissionsAsync(mod.Id);

        var result = await _service.TimeoutUserAsync(mod.Id, targetMod.Id, 24);

        Assert.False(result.Success);
        Assert.Contains("peer", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await _db.UserTimeouts.CountAsync());
    }

    [Fact]
    public async Task TimeoutUserAsync_Mod_CannotTimeoutAdmin()
    {
        var mod = await AddUserAsync(Role.Mod);
        var admin = await AddUserAsync(Role.Admin);
        await AddModPermissionsAsync(mod.Id);

        var result = await _service.TimeoutUserAsync(mod.Id, admin.Id, 24);

        Assert.False(result.Success);
        Assert.Equal(0, await _db.UserTimeouts.CountAsync());
    }

    [Fact]
    public async Task TimeoutUserAsync_Mod_CannotExceedMaxTimeoutHours()
    {
        var mod = await AddUserAsync(Role.Mod);
        var creator = await AddUserAsync(Role.Creator);
        await AddModPermissionsAsync(mod.Id, maxTimeoutHours: 48);

        var result = await _service.TimeoutUserAsync(mod.Id, creator.Id, 72);

        Assert.False(result.Success);
        Assert.Contains("48", result.Error);
        Assert.Equal(0, await _db.UserTimeouts.CountAsync());
    }

    [Fact]
    public async Task TimeoutUserAsync_Creator_CannotTimeout()
    {
        var creator = await AddUserAsync(Role.Creator);
        var target = await AddUserAsync(Role.Creator);

        var result = await _service.TimeoutUserAsync(creator.Id, target.Id, 24);

        Assert.False(result.Success);
        Assert.Equal(0, await _db.UserTimeouts.CountAsync());
    }

    [Fact]
    public async Task TimeoutUserAsync_ActorNotFound_ReturnsFailure()
    {
        var result = await _service.TimeoutUserAsync(Guid.NewGuid(), Guid.NewGuid(), 24);

        Assert.False(result.Success);
    }

    // --- BanUserAsync ---

    [Fact]
    public async Task BanUserAsync_Admin_CanBanCreator()
    {
        var admin = await AddUserAsync(Role.Admin);
        var creator = await AddUserAsync(Role.Creator);

        var result = await _service.BanUserAsync(admin.Id, creator.Id);

        Assert.True(result.Success);
        var banned = await _db.Users.FindAsync(creator.Id);
        Assert.True(banned!.IsBanned);
    }

    [Fact]
    public async Task BanUserAsync_Mod_CannotBan()
    {
        var mod = await AddUserAsync(Role.Mod);
        var creator = await AddUserAsync(Role.Creator);

        var result = await _service.BanUserAsync(mod.Id, creator.Id);

        Assert.False(result.Success);
        var target = await _db.Users.FindAsync(creator.Id);
        Assert.False(target!.IsBanned);
    }

    [Fact]
    public async Task BanUserAsync_Creator_CannotBan()
    {
        var actor = await AddUserAsync(Role.Creator);
        var target = await AddUserAsync(Role.Creator);

        var result = await _service.BanUserAsync(actor.Id, target.Id);

        Assert.False(result.Success);
    }

    [Fact]
    public async Task BanUserAsync_ActorNotFound_ReturnsFailure()
    {
        var result = await _service.BanUserAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.False(result.Success);
    }
}
