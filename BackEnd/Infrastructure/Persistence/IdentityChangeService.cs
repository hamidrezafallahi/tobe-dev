using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Common;
using LanguageInstitute.Application.Common.Identity;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LanguageInstitute.Infrastructure.Persistence;

public sealed class IdentityChangeService(
    IUnitOfWork db, IUserManagementWriteScope writes, IdentityChangeStore store,
    IPasswordHasherService hasher, IIdentityChallengeDelivery delivery, IConfiguration config) : IIdentityChangeService
{
    private const string Requested="IdentityChangeRequested";
    private const string Confirmed="IdentityChangeConfirmed";
    private const string Unavailable="Identity verification is temporarily unavailable.";
    private const string Denied="Identity verification could not be completed.";
    private byte[]? Key()
    {
        try
        {
            var key=Convert.FromBase64String(config["IdentityChange:ChallengeKey"]??"");
            return key.Length==32 ? key : null;
        }
        catch(FormatException) { return null; }
    }
    private static byte[] Digest(byte[] key,params string[] values)
        => HMACSHA256.HashData(key,JsonSerializer.SerializeToUtf8Bytes(values));
    private static byte[] Baseline(byte[] key,Guid id,User actor,User target)
        => Digest(key,"identity-baseline-v1",id.ToString("N"),
            actor.Id.ToString(CultureInfo.InvariantCulture),actor.Role.Name,actor.PasswordHash,actor.UpdatedAt?.Ticks.ToString(CultureInfo.InvariantCulture)??"",
            target.Id.ToString(CultureInfo.InvariantCulture),target.Role.Name,target.PasswordHash,target.Email,target.Phone??"",target.UpdatedAt?.Ticks.ToString(CultureInfo.InvariantCulture)??"");
    private static byte[] CodeDigest(byte[] key,Guid id,int target,string kind,string value,string channel,string code)
        => Digest(key,"identity-code-v1",id.ToString("N"),target.ToString(CultureInfo.InvariantCulture),kind,value,channel,code);
    private static string Code() => RandomNumberGenerator.GetInt32(0,100_000_000).ToString("D8",CultureInfo.InvariantCulture);
    private static bool ValidCode(string? code) => code is { Length:8 } && code.All(c=>c is >= '0' and <= '9');
    private static bool PasswordInput(string? password) => password is { Length:>0 and <=256 };
    private Task<User?> ActiveUser(int? id,CancellationToken ct)
        => db.Users.Include(u=>u.Role).FirstOrDefaultAsync(u=>u.Id==id && u.IsActive && !u.IsDeleted
            && u.Role.IsActive && !u.Role.IsDeleted,ct);
    private static bool Allowed(User? actor,User? target)
        => actor is not null && target is not null && RoleNames.CanAssignRole(actor.Role.Name,target.Role.Name);
    private static string SafeKind(string kind) => JsonSerializer.Serialize(new { kind });

    public async Task<ServiceResult<IdentityChangeTicket>> StartAsync(int? actorId,int targetId,string kind,
        string value,string actorPassword,CancellationToken ct)
    {
        var key=Key();
        if(!store.Enabled || !store.IsPostgres || key is null)
            return ServiceResult<IdentityChangeTicket>.Failed(Unavailable,503);
        if(kind is not ("email" or "phone") || !PasswordInput(actorPassword))
            return ServiceResult<IdentityChangeTicket>.Failed("Invalid identity change request.");
        var normalized=kind=="email" ? IdentityNormalizer.Email(value) : IdentityNormalizer.Phone(value);
        if(normalized.State!=IdentityValueState.Valid || (kind=="email" && IdentityReservation.IsInternalEmail(normalized.Canonical!)))
            return ServiceResult<IdentityChangeTicket>.Failed("Use a valid new identity.");
        string proposed=normalized.Canonical!;
        string oldEmail;
        var id=Guid.NewGuid(); var oldCode=Code(); var newCode=Code();
        while(newCode==oldCode) newCode=Code();
        var expires=DateTimeOffset.UtcNow.AddMinutes(10);
        await using(var tx=await writes.BeginAsync(ct))
        {
            if(!await store.ReadyAsync(ct)) return ServiceResult<IdentityChangeTicket>.Failed(Unavailable,503);
            var actor=await ActiveUser(actorId,ct); var target=await ActiveUser(targetId,ct);
            if(!Allowed(actor,target) || !hasher.VerifyPassword(actor!,actor!.PasswordHash,actorPassword))
                return ServiceResult<IdentityChangeTicket>.Forbidden(Denied);
            // Seed/synthetic accounts have no supported old-channel proof or stable seed lifecycle.
            var old=IdentityNormalizer.Email(target!.Email);
            if(old.State!=IdentityValueState.Valid || IdentityReservation.IsInternalEmail(old.Canonical!))
                return ServiceResult<IdentityChangeTicket>.Forbidden("Current identity requires a separate recovery procedure.");
            oldEmail=old.Canonical!;
            if(kind=="email" && proposed==oldEmail)
                return ServiceResult<IdentityChangeTicket>.Failed("New identity must be different.");
            if(!delivery.CanSend("email",oldEmail) || !delivery.CanSend(kind,proposed))
                return ServiceResult<IdentityChangeTicket>.Failed(Unavailable,503);
            var conflict=await IdentityReservation.CheckAsync(db,kind=="email"?proposed:null,kind=="phone"?proposed:null,targetId,ct);
            if(conflict==IdentityConflict.None) conflict=await store.PendingConflictAsync(kind=="email"?proposed:null,kind=="phone"?proposed:null,ct);
            if(conflict==IdentityConflict.CapacityExceeded) return ServiceResult<IdentityChangeTicket>.Failed(Unavailable,503);
            if(conflict!=IdentityConflict.None) return ServiceResult<IdentityChangeTicket>.Conflict("Identity is already reserved.");
            var since=DateTime.UtcNow.AddMinutes(-10);
            // Persistent request throttles, including delivery failures; no codes or values in audit.
            if(await db.AuditLogs.AnyAsync(a=>a.Action==Requested && a.EntityType==AuditEntityTypes.User && a.EntityId==targetId && a.At>=since,ct)
                || await db.AuditLogs.CountAsync(a=>a.Action==Requested && a.ActorUserId==actorId && a.At>=since,ct)>=5)
                return ServiceResult<IdentityChangeTicket>.Failed("Try again later.",429);
            await store.ExecuteAsync("""DELETE FROM public."IdentityChangeRequests" WHERE "ExpiresAt"<=clock_timestamp()""",ct);
            if(await store.HasPendingTargetAsync(targetId,ct)) return ServiceResult<IdentityChangeTicket>.Conflict("Identity change is already pending.");
            await store.ExecuteAsync("""
                INSERT INTO public."IdentityChangeRequests" ("Id","TargetId","ActorId","Kind","Value","OldDigest","NewDigest","BaselineDigest","ExpiresAt","Attempts")
                VALUES (@id,@target,@actor,@kind,@value,@old,@new,@baseline,@expires,5)
                """,ct,("id",id),("target",targetId),("actor",actor!.Id),("kind",kind),("value",proposed),
                ("old",CodeDigest(key,id,targetId,kind,proposed,"old",oldCode)),("new",CodeDigest(key,id,targetId,kind,proposed,"new",newCode)),
                ("baseline",Baseline(key,id,actor,target)),("expires",expires));
            db.AuditLogs.Add(AuditLog.Create(Requested,AuditEntityTypes.User,targetId,actor.Id,afterJson:SafeKind(kind)));
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }

        // Never hold a database lock while calling external providers. Until both succeed, no confirmation is allowed.
        if(!await delivery.SendAsync("email",oldEmail,oldCode,true,ct)
            || !await delivery.SendAsync(kind,proposed,newCode,false,ct))
            return ServiceResult<IdentityChangeTicket>.Failed(Unavailable,503);
        await using(var tx=await writes.BeginAsync(ct))
        {
            int sent=await store.ExecuteAsync("""
                UPDATE public."IdentityChangeRequests" SET "Delivered"=true WHERE "Id"=@id AND "ExpiresAt">clock_timestamp()
                """,ct,("id",id));
            if(sent!=1) return ServiceResult<IdentityChangeTicket>.Failed(Unavailable,503);
            await tx.CommitAsync(ct);
        }
        return ServiceResult<IdentityChangeTicket>.Ok(new(id,expires,kind));
    }

    public async Task<ServiceResult<IdentityChangeTicket>> PendingAsync(int? targetId,CancellationToken ct)
    {
        if(!store.Enabled || !store.IsPostgres || Key() is null)
            return ServiceResult<IdentityChangeTicket>.Failed(Unavailable,503);
        if(targetId is null) return ServiceResult<IdentityChangeTicket>.Forbidden(Denied);
        await using var tx=await writes.BeginAsync(ct);
        if(!await store.ReadyAsync(ct)) return ServiceResult<IdentityChangeTicket>.Failed(Unavailable,503);
        if(await ActiveUser(targetId,ct) is null) return ServiceResult<IdentityChangeTicket>.Forbidden(Denied);
        var ticket=await store.PendingAsync(targetId.Value,ct);
        return ticket is null ? ServiceResult<IdentityChangeTicket>.NotFound("No pending identity change.") : ServiceResult<IdentityChangeTicket>.Ok(ticket);
    }

    public async Task<ServiceResult<object>> ConfirmAsync(int? targetId,Guid requestId,string password,string oldCode,string newCode,CancellationToken ct)
    {
        var key=Key();
        if(!store.Enabled || !store.IsPostgres || key is null) return ServiceResult<object>.Failed(Unavailable,503);
        if(targetId is null || requestId==Guid.Empty) return ServiceResult<object>.Forbidden(Denied);
        await using var tx=await writes.BeginAsync(ct);
        if(!await store.ReadyAsync(ct)) return ServiceResult<object>.Failed(Unavailable,503);
        var challenge=await store.FindAsync(requestId,targetId.Value,ct);
        if(challenge is null || !challenge.Delivered || challenge.Attempts==0) return ServiceResult<object>.Forbidden(Denied);
        var target=await ActiveUser(targetId,ct);
        var actor=await ActiveUser(challenge.ActorId,ct);
        if(!Allowed(actor,target) || !CryptographicOperations.FixedTimeEquals(challenge.Baseline,Baseline(key,requestId,actor!,target!)))
            return ServiceResult<object>.Forbidden(Denied);
        bool proof=PasswordInput(password) && hasher.VerifyPassword(target!,target!.PasswordHash,password)
            && ValidCode(oldCode) && ValidCode(newCode)
            && CryptographicOperations.FixedTimeEquals(challenge.OldDigest,CodeDigest(key,requestId,targetId.Value,challenge.Kind,challenge.Value,"old",oldCode))
            && CryptographicOperations.FixedTimeEquals(challenge.NewDigest,CodeDigest(key,requestId,targetId.Value,challenge.Kind,challenge.Value,"new",newCode));
        if(!proof)
        {
            await store.ExecuteAsync("""UPDATE public."IdentityChangeRequests" SET "Attempts"="Attempts"-1 WHERE "Id"=@id AND "Attempts">0""",ct,("id",requestId));
            await tx.CommitAsync(ct);
            return ServiceResult<object>.Forbidden(Denied);
        }
        var conflict=await IdentityReservation.CheckAsync(db,challenge.Kind=="email"?challenge.Value:null,challenge.Kind=="phone"?challenge.Value:null,targetId,ct);
        if(conflict!=IdentityConflict.None)
            return ServiceResult<object>.Failed(conflict==IdentityConflict.CapacityExceeded?Unavailable:"Identity is already reserved.",
                conflict==IdentityConflict.CapacityExceeded?503:409);

        if(challenge.Kind=="email")
            target!.ApplyVerifiedEmail(challenge.Value,actor!.Id);
        else
        {
            target!.ApplyVerifiedPhone(challenge.Value,actor!.Id);
            await store.ExecuteAsync("""
                INSERT INTO public."VerifiedUserPhones" ("UserId","Phone","VerifiedAt") VALUES (@target,@phone,clock_timestamp())
                ON CONFLICT ("UserId") DO UPDATE SET "Phone"=EXCLUDED."Phone","VerifiedAt"=EXCLUDED."VerifiedAt"
                """,ct,("target",targetId.Value),("phone",challenge.Value));
        }
        await IdentitySessions.RevokeAllAsync(db,targetId.Value,targetId,ct);
        db.AuditLogs.Add(AuditLog.Create(Confirmed,AuditEntityTypes.User,targetId.Value,targetId,afterJson:
            JsonSerializer.Serialize(new { kind=challenge.Kind, initiatorId=actor!.Id })));
        await db.SaveChangesAsync(ct);
        // One-use consumption, user update, verified binding, audit and session revocation commit together.
        int consumed=await store.ExecuteAsync("""
            DELETE FROM public."IdentityChangeRequests" WHERE "Id"=@id AND "ExpiresAt">clock_timestamp()
            AND "Delivered" AND "Attempts">0
            """,ct,("id",requestId));
        if(consumed!=1) return ServiceResult<object>.Forbidden(Denied); // dispose rolls back identity/audit/session writes
        await tx.CommitAsync(ct);
        return ServiceResult<object>.Ok(new { changed=true, reauthenticate=true });
    }
}
