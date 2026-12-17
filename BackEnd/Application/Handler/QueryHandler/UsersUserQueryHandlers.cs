using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Users;

public class GetUsersQueryHandler(IUnitOfWork db) : IRequestHandler<GetUsersQuery, ServiceResult<List<UserDto>>>
{
    public async Task<ServiceResult<List<UserDto>>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var query = db.Users.Include(u => u.Role).AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Role))
            query = query.Where(u => u.Role.Name == request.Role);
        else
            // One account per public-link visitor; they would crowd out the institute's real users.
            query = query.Where(u => u.Role.Name != RoleNames.Guest);

        // Role-specific lookups populate teacher/student selectors; the main directory is newest first.
        var ordered = string.IsNullOrWhiteSpace(request.Role)
            ? query.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id)
            : query.OrderBy(u => (u.FirstName + " " + u.LastName)).ThenBy(u => u.Id);
        var users = await ordered
            .Select(u => new UserDto(u.Id, u.Email ?? "", (u.FirstName + " " + u.LastName), u.Phone, u.Role.Name, u.IsActive, u.MustChangePassword, u.FirstName, u.LastName))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<UserDto>>.Ok(users);
    }
}

public class GetUserByIdQueryHandler(IUnitOfWork db) : IRequestHandler<GetUserByIdQuery, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        if (user is null)
            return ServiceResult<UserDto>.Failed("User not found.");

        return ServiceResult<UserDto>.Ok(new UserDto(
            user.Id, user.Email ?? "", user.FullName, user.Phone, user.Role.Name, user.IsActive, user.MustChangePassword, user.FirstName, user.LastName));
    }
}



public class GetUserLoginIdentityQueryHandler(IUnitOfWork db) : IRequestHandler<GetUserLoginIdentityQuery, ServiceResult<UserLoginIdentityDto>>
{
    public async Task<ServiceResult<UserLoginIdentityDto>> Handle(GetUserLoginIdentityQuery request, CancellationToken cancellationToken)
    {
        var callerRole = await UserRoleGuard.CallerRoleAsync(db, request.CurrentUserId, cancellationToken);
        var target = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id && !u.IsDeleted, cancellationToken);
        if (!RoleNames.HasStaffAccess(callerRole) || target is null || !RoleNames.CanAssignRole(callerRole, target.Role.Name))
            return ServiceResult<UserLoginIdentityDto>.Forbidden("You cannot change an account with this role.");
        return ServiceResult<UserLoginIdentityDto>.Ok(new(target.IsForeignNational, target.Username));
    }
}
