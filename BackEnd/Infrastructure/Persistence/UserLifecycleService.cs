using Common;
using LanguageInstitute.Application.Common.Identity;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LanguageInstitute.Infrastructure.Persistence;

public sealed class UserLifecycleService(AppDbContext context,IUnitOfWork db,IUserManagementWriteScope writes,
    UserLifecycleSql store,IPasswordHasherService hasher,IConfiguration config) : IUserLifecycleService
{
    private const string Denied="You cannot manage this account.";
    private const string LastDirector="At least one active Director is required.";
    private Task<User?> Actor(int? id,CancellationToken ct) => context.Users.Include(u=>u.Role)
        .FirstOrDefaultAsync(u=>u.Id==id && u.IsActive && !u.IsDeleted && u.Role.IsActive && !u.Role.IsDeleted,ct);
    private Task<User?> Target(int id,CancellationToken ct) => context.Users.IgnoreQueryFilters().Include(u=>u.Role)
        .FirstOrDefaultAsync(u=>u.Id==id,ct);
    private static bool Allowed(User? actor,User? target) => actor is not null && target is not null
        && actor.Id!=target.Id && RoleNames.CanAssignRole(actor.Role.Name,target.Role.Name);
    private Task<bool> OtherDirector(int id,CancellationToken ct) => context.Users.AnyAsync(u=>u.Id!=id && u.IsActive
        && !u.IsDeleted && u.Role.Name==RoleNames.Director && u.Role.IsActive && !u.Role.IsDeleted,ct);
    private void Audit(string action,User target,int actorId,bool beforeActive,bool beforeDeleted)
        => context.AuditLogs.Add(AuditLog.Create(action,AuditEntityTypes.User,target.Id,actorId,
            beforeJson:System.Text.Json.JsonSerializer.Serialize(new { isActive=beforeActive,isDeleted=beforeDeleted }),
            afterJson:System.Text.Json.JsonSerializer.Serialize(new { isActive=target.IsActive,isDeleted=target.IsDeleted })));

    public async Task<ServiceResult<ManagedUserPage>> ListAsync(int? actorId,string state,int page,int take,CancellationToken ct)
    {
        if(state is not ("all" or "active" or "inactive" or "deleted") || page<1 || page>10000 || take<1 || take>100)
            return ServiceResult<ManagedUserPage>.Failed("Invalid user directory filter.");
        var actor=await Actor(actorId,ct);
        if(actor is null || !RoleNames.HasStaffAccess(actor.Role.Name)) return ServiceResult<ManagedUserPage>.Forbidden(Denied);
        var roles=RoleNames.All.Where(role=>RoleNames.CanAssignRole(actor.Role.Name,role)).ToArray();
        var query=context.Users.IgnoreQueryFilters().AsNoTracking().Where(u=>roles.Contains(u.Role.Name));
        query=state switch
        {
            "active"=>query.Where(u=>!u.IsDeleted && u.IsActive),
            "inactive"=>query.Where(u=>!u.IsDeleted && !u.IsActive),
            "deleted"=>query.Where(u=>u.IsDeleted),
            _=>query
        };
        int total=await query.CountAsync(ct);
        var items=await query.OrderByDescending(u=>u.Id).Skip((page-1)*take).Take(take)
            .Select(u=>new ManagedUser(u.Id,u.Email ?? "",u.FullName,u.Phone,u.Role.Name,u.IsActive && !u.IsDeleted,u.IsDeleted,u.DeletedAt))
            .ToListAsync(ct);
        return ServiceResult<ManagedUserPage>.Ok(new(items,total,page,take));
    }

    public async Task<ServiceResult<object>> SetActiveAsync(int? actorId,int targetId,bool active,CancellationToken ct)
    {
        await using var tx=await writes.BeginAsync(ct);
        var actor=await Actor(actorId,ct);var target=await Target(targetId,ct);
        if(!Allowed(actor,target)) return ServiceResult<object>.Forbidden(Denied);
        if(target!.IsDeleted) return ServiceResult<object>.Conflict("Restore the deleted account first.");
        if(active && (!target.Role.IsActive || target.Role.IsDeleted)) return ServiceResult<object>.Conflict("Account role is unavailable.");
        if(!active && target.IsActive && target.Role.Name==RoleNames.Director && !await OtherDirector(targetId,ct))
            return ServiceResult<object>.Conflict(LastDirector);
        if(target.IsActive==active) return ServiceResult<object>.Ok(new { changed=false,isActive=active });
        bool before=target.IsActive;
        target.SetActive(active,actor!.Id);
        await IdentitySessions.RevokeAllAsync(db,targetId,actor.Id,ct);
        Audit(active?"UserActivated":"UserDeactivated",target,actor.Id,before,false);
        await context.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return ServiceResult<object>.Ok(new { changed=true,isActive=active });
    }

    public async Task<ServiceResult<object>> RestoreAsync(int? actorId,int targetId,CancellationToken ct)
    {
        await using var tx=await writes.BeginAsync(ct);
        var actor=await Actor(actorId,ct);var target=await Target(targetId,ct);
        if(!Allowed(actor,target)) return ServiceResult<object>.Forbidden(Denied);
        if(!target!.IsDeleted) return ServiceResult<object>.Conflict("Account is not deleted.");
        if(target.Role.IsDeleted || !target.Role.IsActive) return ServiceResult<object>.Conflict("Account role is unavailable.");
        if (target.Username is not null &&
            await LoginNamePolicy.IsTakenAsync(db,target.Username,targetId,ct))
            return ServiceResult<object>.Conflict("Username is already registered.");
        var email=IdentityNormalizer.Email(target.Email);var phone=IdentityNormalizer.Phone(target.Phone);
        if(email.State==IdentityValueState.Invalid || (email.State==IdentityValueState.Missing && target.Username is null) || phone.State==IdentityValueState.Invalid)
            return ServiceResult<object>.Conflict("Identity requires manual review.");
        var conflict=await IdentityReservation.CheckAsync(db,email.Canonical,null,targetId,ct);
        if(conflict!=IdentityConflict.None) return ServiceResult<object>.Failed("Identity requires manual review.",conflict==IdentityConflict.CapacityExceeded?503:409);
        bool before=target.IsActive;
        target.RestoreInactive(actor!.Id);
        await IdentitySessions.RevokeAllAsync(db,targetId,actor.Id,ct);
        Audit("UserRestored",target,actor.Id,before,true);
        await context.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return ServiceResult<object>.Ok(new { restored=true,isActive=false });
    }

    public async Task<ServiceResult<object>> HardDeleteAsync(int? actorId,int targetId,bool confirmed,string currentPassword,CancellationToken ct)
    {
        await using var tx=await writes.BeginAsync(ct);
        var actor=await Actor(actorId,ct);var target=await Target(targetId,ct);
        if(!Allowed(actor,target) || !RoleNames.HasDirectorAccess(actor!.Role.Name)) return ServiceResult<object>.Forbidden(Denied);
        if(!confirmed || currentPassword is not {Length:>0 and <=256} ||
            !hasher.VerifyPassword(actor,actor.PasswordHash,currentPassword))
            return ServiceResult<object>.Forbidden("Explicit confirmation and current password are required.");
        if(!target!.IsDeleted || target.IsActive) return ServiceResult<object>.Conflict("Only an inactive soft-deleted account may be permanently deleted.");
        if(IdentityReservation.IsInternalEmail(target.Email?.Trim().ToLowerInvariant()))
            return ServiceResult<object>.Conflict("A protected internal account cannot be permanently deleted.");
        // No production enablement until actual semantic dependency review and maintenance fence.
        if(!config.GetValue<bool>("UserLifecycle:HardDeleteEnabled") || !store.IsPostgres)
            return ServiceResult<object>.Failed("Permanent deletion is not enabled.",503);
        var decision=await new UserLifecycleDependencies(context,store).CheckAsync(targetId,ct);
        if(decision!=HardDeleteDecision.Clear)
            return ServiceResult<object>.Failed(decision==HardDeleteDecision.Protected
                ?"Protected records prevent permanent deletion.":"Permanent deletion safety check is unavailable.",
                decision==HardDeleteDecision.Protected?409:503);
        await store.ExecuteAsync("""DELETE FROM public."RefreshTokens" WHERE "UserId"=@target""",ct,("target",targetId));
        await using(var probe=store.Command("""SELECT to_regclass('public."VerifiedUserPhones"') IS NOT NULL"""))
        {
            if(await probe.ExecuteScalarAsync(ct) is true)
                await store.ExecuteAsync("""DELETE FROM public."VerifiedUserPhones" WHERE "UserId"=@target""",ct,("target",targetId));
        }
        context.AuditLogs.Add(AuditLog.Create("UserHardDeleted",AuditEntityTypes.User,targetId,actor.Id,
            beforeJson:"{\"isDeleted\":true}",afterJson:"{\"permanentlyDeleted\":true}"));
        context.Users.Remove(target);
        await context.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return ServiceResult<object>.Ok(new { permanentlyDeleted=true });
    }
}
