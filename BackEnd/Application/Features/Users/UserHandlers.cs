using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Users;

public record GetUsersQuery(string? Role = null) : IRequest<ServiceResult<List<UserDto>>>;

public class GetUsersQueryHandler(IAppDbContext db) : IRequestHandler<GetUsersQuery, ServiceResult<List<UserDto>>>
{
    public async Task<ServiceResult<List<UserDto>>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var query = db.Users.Include(u => u.Role).AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Role))
            query = query.Where(u => u.Role.Name == request.Role);

        var users = await query.OrderBy(u => u.FullName)
            .Select(u => new UserDto(u.Id, u.Email, u.FullName, u.Phone, u.Role.Name, u.IsActive, u.MustChangePassword))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<UserDto>>.Ok(users);
    }
}

public record GetUserByIdQuery(int Id) : IRequest<ServiceResult<UserDto>>;

public class GetUserByIdQueryHandler(IAppDbContext db) : IRequestHandler<GetUserByIdQuery, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        if (user is null)
            return ServiceResult<UserDto>.Failed("User not found.");

        return ServiceResult<UserDto>.Ok(new UserDto(
            user.Id, user.Email, user.FullName, user.Phone, user.Role.Name, user.IsActive, user.MustChangePassword));
    }
}

public record CreateUserCommand(
    string Email,
    string Password,
    string FullName,
    string Role,
    string? Phone,
    int? CurrentUserId) : IRequest<ServiceResult<UserDto>>;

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
    IAppDbContext db,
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

public record UpdateUserCommand(
    int Id,
    string FullName,
    string? Phone,
    string? Role,
    bool IsActive,
    string? NewPassword,
    int? CurrentUserId) : IRequest<ServiceResult<UserDto>>;

public class UpdateUserCommandHandler(
    IAppDbContext db,
    IPasswordHasherService passwordHasher,
    IAuditLogWriter auditLog) : IRequestHandler<UpdateUserCommand, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        if (user is null)
            return ServiceResult<UserDto>.Failed("User not found.");

        user.UpdateProfile(request.FullName, request.Phone, request.CurrentUserId);
        user.SetActive(request.IsActive, request.CurrentUserId);

        var beforeRole = user.Role.Name;
        string roleName = beforeRole;
        var roleChanged = false;
        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            var matched = RoleNames.All.FirstOrDefault(r =>
                string.Equals(r, request.Role, StringComparison.OrdinalIgnoreCase));
            if (matched is null)
                return ServiceResult<UserDto>.Failed("Invalid role.");

            var role = await db.Roles.FirstAsync(r => r.Name == matched, cancellationToken);
            if (role.Id != user.RoleId)
            {
                user.ChangeRole(role.Id, request.CurrentUserId);
                roleChanged = true;
            }

            roleName = role.Name;
        }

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

public record DeleteUserCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

public class DeleteUserCommandHandler(IAppDbContext db) : IRequestHandler<DeleteUserCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        if (user is null)
            return ServiceResult<object>.Failed("User not found.");

        user.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}
