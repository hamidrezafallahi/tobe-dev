using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LanguageInstitute.Application.Features.Identity;

public class GetMeQueryHandler(IUnitOfWork db) : IRequestHandler<GetMeQuery, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user is null)
            return ServiceResult<UserDto>.Failed("User not found.");

        return ServiceResult<UserDto>.Ok(new UserDto(
            user.Id, user.Email ?? "", user.FullName, user.Phone, user.Role.Name, user.IsActive, user.MustChangePassword, user.FirstName, user.LastName));
    }
}


