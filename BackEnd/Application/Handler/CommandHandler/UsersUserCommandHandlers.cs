using Common;
using FluentValidation;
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
    IPasswordHasherService passwordHasher) : IRequestHandler<CreateUserCommand, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            return ServiceResult<UserDto>.Failed("Password is required (minimum 8 characters).");

        var roleName = RoleNames.All.FirstOrDefault(r =>
            string.Equals(r, request.Role, StringComparison.OrdinalIgnoreCase));
        if (roleName is null)
            return ServiceResult<UserDto>.Failed("Invalid role.");

        var callerRole = await UserRoleGuard.CallerRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (!RoleNames.CanAssignRole(callerRole, roleName))
            return ServiceResult<UserDto>.Forbidden("You cannot create an account with this role.");

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
            return ServiceResult<UserDto>.Failed("Email is already registered.");

        var role = await db.Roles.FirstOrDefaultAsync(r => r.Name == roleName, cancellationToken);
        if (role is null)
            return ServiceResult<UserDto>.Failed("Role not found.");

        var user = User.Create(email, "temp", request.FullName, role.Id, request.Phone, request.CurrentUserId);
        user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password), request.CurrentUserId);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<UserDto>.Ok(new UserDto(
            user.Id, user.Email, user.FullName, user.Phone, role.Name, user.IsActive, user.MustChangePassword));
    }
}

public class UpdateUserCommandHandler(
    IUnitOfWork db,
    IPasswordHasherService passwordHasher,
    IAuditLogWriter auditLog) : IRequestHandler<UpdateUserCommand, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        if (user is null)
            return ServiceResult<UserDto>.Failed("User not found.");

        // Editing covers password resets, so managing a higher account is as risky as creating one.
        var callerRole = await UserRoleGuard.CallerRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (!RoleNames.CanAssignRole(callerRole, user.Role.Name))
            return ServiceResult<UserDto>.Forbidden("You cannot change an account with this role.");

        var beforeRole = user.Role.Name;
        string roleName = beforeRole;
        var roleChanged = false;
        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            var matched = RoleNames.All.FirstOrDefault(r =>
                string.Equals(r, request.Role, StringComparison.OrdinalIgnoreCase));
            if (matched is null)
                return ServiceResult<UserDto>.Failed("Invalid role.");
            if (!RoleNames.CanAssignRole(callerRole, matched))
                return ServiceResult<UserDto>.Forbidden("You cannot assign this role.");

            var role = await db.Roles.FirstAsync(r => r.Name == matched, cancellationToken);
            if (role.Id != user.RoleId)
            {
                user.ChangeRole(role.Id, request.CurrentUserId);
                roleChanged = true;
            }

            roleName = role.Name;
        }

        if (!request.KeepEmptyProfileFields || request.FullName is not null || request.Phone is not null)
            user.UpdateProfile(
                request.FullName ?? (request.KeepEmptyProfileFields ? user.FullName : string.Empty),
                request.KeepEmptyProfileFields ? request.Phone ?? user.Phone : request.Phone,
                request.CurrentUserId);
        if (request.IsActive is bool isActive)
            user.SetActive(isActive, request.CurrentUserId);

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
            user.SetPasswordHash(passwordHasher.HashPassword(user, request.NewPassword), request.CurrentUserId);

        await db.SaveChangesAsync(cancellationToken);

        if (roleChanged)
        {
            await auditLog.WriteAsync(
                AuditActions.RoleChanged,
                AuditEntityTypes.User,
                user.Id,
                request.CurrentUserId,
                before: new { Role = beforeRole },
                after: new { Role = roleName },
                cancellationToken);
        }

        return ServiceResult<UserDto>.Ok(new UserDto(
            user.Id, user.Email, user.FullName, user.Phone, roleName, user.IsActive, user.MustChangePassword));
    }
}

public class DeleteUserCommandHandler(IUnitOfWork db) : IRequestHandler<DeleteUserCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        if (user is null)
            return ServiceResult<object>.Failed("User not found.");

        var callerRole = await UserRoleGuard.CallerRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (!RoleNames.CanAssignRole(callerRole, user.Role.Name))
            return ServiceResult<object>.Forbidden("You cannot delete an account with this role.");

        user.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

internal static class UserRoleGuard
{
    public static Task<string?> CallerRoleAsync(IUnitOfWork db, int? callerUserId, CancellationToken cancellationToken)
        => db.Users
            .Where(u => u.Id == callerUserId)
            .Select(u => (string?)u.Role.Name)
            .FirstOrDefaultAsync(cancellationToken);
}


