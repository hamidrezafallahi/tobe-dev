using LanguageInstitute.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Common.Identity;

public static class IdentitySessions
{
    // Caller must hold the same Users write transaction as login, refresh and management.
    public static async Task RevokeAllAsync(IUnitOfWork db,int userId,int? actorId,CancellationToken ct)
    {
        var sessions=await db.RefreshTokens.Where(t=>t.UserId==userId && !t.IsRevoked).ToListAsync(ct);
        foreach(var session in sessions) session.Revoke(currentUserId:actorId);
    }
}
