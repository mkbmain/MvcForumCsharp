using Microsoft.EntityFrameworkCore;
using MvcForum.Database;
using MvcForum.Database.Entities;

namespace MvcForum.Auth;

public class ModActionService : IModActionService
{
    private readonly AppDbContext _db;

    public ModActionService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ModActionResult> TimeoutUserAsync(Guid actorId, Guid targetUserId, int durationHours)
    {
        var actor = await _db.Users
            .Include(u => u.ModPermissions)
            .FirstOrDefaultAsync(u => u.Id == actorId);

        if (actor is null)
            return ModActionResult.Fail("Actor not found.");

        if (actor.Role is not (Role.Mod or Role.Admin))
            return ModActionResult.Fail("Insufficient role to issue timeouts.");

        var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == targetUserId);

        if (target is null)
            return ModActionResult.Fail("Target user not found.");

        if (actor.Role == Role.Mod && target.Role != Role.Creator)
            return ModActionResult.Fail("Mods cannot act on peer Mods or Admins.");

        if (actor.Role == Role.Mod)
        {
            var maxHours = actor.ModPermissions?.MaxTimeoutHours ?? 48;
            if (durationHours > maxHours)
                return ModActionResult.Fail($"Duration exceeds your limit of {maxHours} hours.");
        }

        _db.UserTimeouts.Add(new UserTimeout
        {
            Id = Guid.NewGuid(),
            UserId = targetUserId,
            IssuedById = actorId,
            ExpiresAt = DateTime.UtcNow.AddHours(durationHours),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        return ModActionResult.Ok();
    }

    public async Task<ModActionResult> BanUserAsync(Guid actorId, Guid targetUserId)
    {
        var actor = await _db.Users.FirstOrDefaultAsync(u => u.Id == actorId);

        if (actor is null)
            return ModActionResult.Fail("Actor not found.");

        if (actor.Role != Role.Admin)
            return ModActionResult.Fail("Only Admins can ban users.");

        var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == targetUserId);

        if (target is null)
            return ModActionResult.Fail("Target user not found.");

        target.IsBanned = true;
        await _db.SaveChangesAsync();

        return ModActionResult.Ok();
    }
}
