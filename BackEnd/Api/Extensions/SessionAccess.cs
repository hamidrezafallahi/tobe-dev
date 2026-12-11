using System.Security.Claims;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Api;

internal static class SessionAccess
{
    internal static async Task<bool> IsCurrentAsync(ClaimsPrincipal? principal,AppDbContext db,CancellationToken ct)
    {
        int? userId=principal?.GetUserId();
        if(userId is null || !int.TryParse(principal?.FindFirstValue("tobe_session_id"),out int sessionId) || sessionId<=0)
            return false;
        var role=principal!.GetRole();
        var now=DateTime.UtcNow;
        if(!long.TryParse(principal.FindFirstValue("exp"),out var exp) || exp<=new DateTimeOffset(now).ToUnixTimeSeconds()) return false;
        return await db.RefreshTokens.AnyAsync(t=>t.Id==sessionId && t.UserId==userId && !t.IsRevoked && !t.IsDeleted
            && t.ExpiryDate>now && t.User.IsActive && !t.User.IsDeleted && t.User.Role.IsActive
            && !t.User.Role.IsDeleted && t.User.Role.Name==role,ct);
    }
}
