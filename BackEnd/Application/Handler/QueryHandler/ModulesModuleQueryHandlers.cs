using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Modules;

public class GetClassModulesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassModulesQuery, ServiceResult<List<ClassModuleDto>>>
{
    public async Task<ServiceResult<List<ClassModuleDto>>> Handle(
        GetClassModulesQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<ClassModuleDto>>.NotFound("Class not found.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<ClassModuleDto>>.NotFound("User not found.");

        var role = user.Role.Name;
        var manageError = await ModuleAuth.CanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);

        var query = db.ClassModules.Where(m => m.ClassId == request.ClassId);
        if (manageError is not null)
        {
            if (!role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<List<ClassModuleDto>>.Forbidden(manageError);

            var enrolled = await db.ClassEnrollments.AnyAsync(e =>
                e.ClassId == request.ClassId
                && e.StudentUserId == request.CurrentUserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended),
                cancellationToken);
            if (!enrolled)
                return ServiceResult<List<ClassModuleDto>>.Forbidden("Not enrolled in this class.");

            query = query.Where(m => m.IsPublished);
        }

        var items = await query
            .OrderBy(m => m.SortOrder)
            .Select(m => ModuleMap.ToDto(m))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassModuleDto>>.Ok(items);
    }
}


