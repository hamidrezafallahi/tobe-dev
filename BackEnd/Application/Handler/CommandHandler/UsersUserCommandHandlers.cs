using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Identity;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Users;

public class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.FullName).NotEmpty();
        RuleFor(x => x.Role).NotEmpty()
            .Must(r => RoleNames.All.Contains(r, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Invalid role.");
    }
}

public class CreateUserCommandHandler(
    IUnitOfWork db,
    IPasswordHasherService passwordHasher,
    IUserManagementWriteScope writes,
    IIdentityReservationStore pending) : IRequestHandler<CreateUserCommand, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            return ServiceResult<UserDto>.Failed("Password is required (minimum 8 characters).");

        var roleName = RoleNames.All.FirstOrDefault(r =>
            string.Equals(r, request.Role, StringComparison.OrdinalIgnoreCase));
        if (roleName is null)
            return ServiceResult<UserDto>.Failed("Invalid role.");

        await using var tx = await writes.BeginAsync(cancellationToken);
        var callerRole = await UserRoleGuard.CallerRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (!RoleNames.CanAssignRole(callerRole, roleName))
            return ServiceResult<UserDto>.Forbidden("You cannot create an account with this role.");

        var email = IdentityNormalizer.Email(request.Email);
        var phone = IdentityNormalizer.Phone(request.Phone);
        if (email.State != IdentityValueState.Valid || IdentityReservation.IsInternalEmail(email.Canonical!))
            return ServiceResult<UserDto>.Failed("Use a valid email address.");
        if (phone.State == IdentityValueState.Invalid)
            return ServiceResult<UserDto>.Failed("Use a valid phone number.");
        var conflict = await IdentityReservation.CheckAsync(db, email.Canonical!, phone.Canonical, null, cancellationToken);
        if (conflict == IdentityConflict.None)
            conflict = await pending.PendingConflictAsync(email.Canonical, phone.Canonical, cancellationToken);
        if (conflict == IdentityConflict.Email)
            return ServiceResult<UserDto>.Conflict("Email is already registered.");
        if (conflict == IdentityConflict.Phone)
            return ServiceResult<UserDto>.Conflict("Phone is already registered.");
        if (conflict == IdentityConflict.CapacityExceeded)
            return ServiceResult<UserDto>.Failed("Identity check is temporarily unavailable.", 503);

        var role = await db.Roles.FirstOrDefaultAsync(r => r.Name == roleName, cancellationToken);
        if (role is null)
            return ServiceResult<UserDto>.Failed("Role not found.");

        var user = User.Create(email.Canonical!, "temp", request.FullName, role.Id, phone.Canonical, request.CurrentUserId);
        user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password), request.CurrentUserId);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return ServiceResult<UserDto>.Ok(new UserDto(
            user.Id, user.Email, user.FullName, user.Phone, role.Name, user.IsActive, user.MustChangePassword));
    }
}

public class UpdateUserCommandHandler(
    IUnitOfWork db,
    IPasswordHasherService passwordHasher,
    IAuditLogWriter auditLog,
    IUserManagementWriteScope writes) : IRequestHandler<UpdateUserCommand, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var callerRole = await UserRoleGuard.CallerRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (!RoleNames.HasStaffAccess(callerRole))
            return ServiceResult<UserDto>.Forbidden("You cannot change an account with this role.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id && !u.IsDeleted, cancellationToken);
        if (user is null)
            return ServiceResult<UserDto>.Failed("User not found.");
        if (!RoleNames.CanAssignRole(callerRole, user.Role.Name))
            return ServiceResult<UserDto>.Forbidden("You cannot change an account with this role.");

        // Validate ALL fields before making tracked mutations. Identity activation is not available.
        if (request.EmailSpecified || request.Email is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Email))
                return ServiceResult<UserDto>.Failed("Email is required.");
            if (!string.Equals(request.Email.Trim().ToLowerInvariant(), user.Email, StringComparison.Ordinal))
                return ServiceResult<UserDto>.Forbidden("Identity changes require ownership verification.");
        }

        if (request.PhoneSpecified || request.Phone is not null)
        {
            // Null/blank echo is compatible for accounts without a number, never clears an existing number.
            if (!IdentityReservation.IsSamePhone(user.Phone, request.Phone))
                return ServiceResult<UserDto>.Forbidden("Identity changes require ownership verification.");
        }

        bool rename = request.FullNameSpecified || request.FullName is not null;
        if (rename && (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length > 200))
            return ServiceResult<UserDto>.Failed("Full name is required and must not exceed 200 characters.");
        if (request.IsActiveSpecified && request.IsActive is null)
            return ServiceResult<UserDto>.Failed("IsActive must be true or false.");

        var beforeRole = user.Role.Name;
        var roleName = beforeRole;
        Role? proposedRole = null;
        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            var matched = RoleNames.All.FirstOrDefault(r =>
                string.Equals(r, request.Role, StringComparison.OrdinalIgnoreCase));
            if (matched is null)
                return ServiceResult<UserDto>.Failed("Invalid role.");
            if (!RoleNames.CanAssignRole(callerRole, matched))
                return ServiceResult<UserDto>.Forbidden("You cannot assign this role.");
            proposedRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == matched, cancellationToken);
            if (proposedRole is null)
                return ServiceResult<UserDto>.Failed("Role not found.");
            roleName = proposedRole.Name;
        }

        bool roleChanged = proposedRole is not null && proposedRole.Id != user.RoleId;
        bool stateChanged = request.IsActive is bool state && state != user.IsActive;
        bool beforeActive = user.IsActive;
        bool resetPassword = !string.IsNullOrWhiteSpace(request.NewPassword);
        if (request.Id == request.CurrentUserId &&
            (roleChanged || request.IsActive == false || resetPassword))
            return ServiceResult<UserDto>.Forbidden("You cannot change your own role, deactivate or reset your own account here.");

        if (resetPassword && (request.NewPassword!.Length < 8 || request.NewPassword.Length > 256))
            return ServiceResult<UserDto>.Failed("Use a password between 8 and 256 characters.");

        if (user.IsActive && string.Equals(beforeRole, RoleNames.Director, StringComparison.OrdinalIgnoreCase) &&
            (request.IsActive == false || !string.Equals(roleName, RoleNames.Director, StringComparison.OrdinalIgnoreCase)) &&
            !await UserRoleGuard.HasOtherActiveDirectorAsync(db, user.Id, cancellationToken))
            return ServiceResult<UserDto>.Conflict("At least one active Director is required.");

        if (roleChanged) user.ChangeRole(proposedRole!.Id, request.CurrentUserId);
        if (rename && !string.Equals(request.FullName!.Trim(), user.FullName, StringComparison.Ordinal))
            user.Rename(request.FullName, request.CurrentUserId);
        if (stateChanged) user.SetActive(request.IsActive!.Value, request.CurrentUserId);
        if (resetPassword)
            user.SetPasswordHash(passwordHasher.HashPassword(user, request.NewPassword!), request.CurrentUserId);

        if (roleChanged || stateChanged || resetPassword)
            await IdentitySessions.RevokeAllAsync(db,user.Id,request.CurrentUserId,cancellationToken);
        if(roleChanged)
            db.AuditLogs.Add(AuditLog.Create(AuditActions.RoleChanged,AuditEntityTypes.User,user.Id,request.CurrentUserId,
                System.Text.Json.JsonSerializer.Serialize(new { role=beforeRole }),
                System.Text.Json.JsonSerializer.Serialize(new { role=roleName })));
        if(stateChanged)
            db.AuditLogs.Add(AuditLog.Create(user.IsActive?"UserActivated":"UserDeactivated",AuditEntityTypes.User,user.Id,request.CurrentUserId,
                System.Text.Json.JsonSerializer.Serialize(new { isActive=beforeActive }),
                System.Text.Json.JsonSerializer.Serialize(new { isActive=user.IsActive })));
        if(resetPassword)
            db.AuditLogs.Add(AuditLog.Create("UserPasswordReset",AuditEntityTypes.User,user.Id,request.CurrentUserId));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return ServiceResult<UserDto>.Ok(new UserDto(
            user.Id, user.Email, user.FullName, user.Phone, roleName, user.IsActive, user.MustChangePassword));
    }
}

public class DeleteUserCommandHandler(IUnitOfWork db, IUserManagementWriteScope writes)
    : IRequestHandler<DeleteUserCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var callerRole = await UserRoleGuard.CallerRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (!RoleNames.HasStaffAccess(callerRole))
            return ServiceResult<object>.Forbidden("You cannot delete an account with this role.");
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id && !u.IsDeleted, cancellationToken);
        if (user is null)
            return ServiceResult<object>.Failed("User not found.");
        if (!RoleNames.CanAssignRole(callerRole, user.Role.Name))
            return ServiceResult<object>.Forbidden("You cannot delete an account with this role.");
        if (request.Id == request.CurrentUserId)
            return ServiceResult<object>.Forbidden("You cannot delete your own account.");
        if (user.IsActive && string.Equals(user.Role.Name, RoleNames.Director, StringComparison.OrdinalIgnoreCase) &&
            !await UserRoleGuard.HasOtherActiveDirectorAsync(db, user.Id, cancellationToken))
            return ServiceResult<object>.Conflict("At least one active Director is required.");

        bool beforeActive = user.IsActive;
        user.SoftDelete(request.CurrentUserId);
        await IdentitySessions.RevokeAllAsync(db,user.Id,request.CurrentUserId,cancellationToken);
        db.AuditLogs.Add(AuditLog.Create("UserSoftDeleted",AuditEntityTypes.User,user.Id,request.CurrentUserId,
            System.Text.Json.JsonSerializer.Serialize(new { isActive=beforeActive,isDeleted=false }),
            System.Text.Json.JsonSerializer.Serialize(new { isActive=false,isDeleted=true })));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

internal static class UserRoleGuard
{
    public static Task<string?> CallerRoleAsync(IUnitOfWork db, int? callerUserId, CancellationToken cancellationToken)
        => db.Users
            .Where(u => u.Id == callerUserId && u.IsActive && !u.IsDeleted && u.Role.IsActive && !u.Role.IsDeleted)
            .Select(u => (string?)u.Role.Name)
            .FirstOrDefaultAsync(cancellationToken);

    public static Task<bool> HasOtherActiveDirectorAsync(IUnitOfWork db, int targetId, CancellationToken cancellationToken)
        => db.Users.AnyAsync(u => u.Id != targetId && u.IsActive && !u.IsDeleted
            && u.Role.IsActive && !u.Role.IsDeleted && u.Role.Name == RoleNames.Director, cancellationToken);
}
