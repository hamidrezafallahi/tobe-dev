using System.Security.Cryptography;
using System.Text;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Common.Identity;

public static class RefreshSecrets
{
    // New tokens are 64 random bytes, base64url without padding. Never accept a stored digest as a credential.
    public static bool IsToken(string? value) => value is { Length:86 } &&
        value.All(c=>c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_');
    public static string Digest(string raw) => "sha256:"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    public static async Task<RefreshToken?> FindAsync(IUnitOfWork db,string raw,CancellationToken ct)
    {
        if(!IsToken(raw)) return null;
        var digest=Digest(raw);
        // Legacy raw rows accepted only as a transitional compatibility path. Never return raw values.
        return await db.RefreshTokens.IgnoreQueryFilters().FirstOrDefaultAsync(t=>t.Token==digest || t.Token==raw,ct);
    }

    // Under shared Users lock. Revoke a rotated chain; a malformed/cyclic/oversized chain fails closed
    // by revoking the user's remaining sessions. Keep successor pointers on already-revoked rows.
    public static async Task RevokeChainAsync(IUnitOfWork db,RefreshToken start,CancellationToken ct)
    {
        var current=start;
        var seen=new HashSet<int>();
        for(int n=0;n<1024;n++)
        {
            if(!seen.Add(current.Id)) break;
            var next=current.ReplacedByToken;
            if(!current.IsRevoked) current.Revoke(currentUserId:current.UserId);
            if(string.IsNullOrEmpty(next)) return;
            var lookup=IsToken(next)?Digest(next):next;
            var successor=await db.RefreshTokens.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t=>t.UserId==start.UserId && (t.Token==next || t.Token==lookup),ct);
            if(successor is null) break;
            current=successor;
        }
        await IdentitySessions.RevokeAllAsync(db,start.UserId,start.UserId,ct);
    }
}
