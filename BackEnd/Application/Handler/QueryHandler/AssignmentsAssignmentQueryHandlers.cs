using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Assignments;

public class GetClassAssignmentsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassAssignmentsQuery, ServiceResult<List<ClassAssignmentDto>>>
{
    public async Task<ServiceResult<List<ClassAssignmentDto>>> Handle(
        GetClassAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<ClassAssignmentDto>>.NotFound("Class not found.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<ClassAssignmentDto>>.NotFound("User not found.");

        var manageError = await AssignmentAuth.CanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);

        if (manageError is not null)
        {
            if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<List<ClassAssignmentDto>>.Forbidden(manageError ?? "Forbidden.");

            var enrolled = await db.ClassEnrollments.AnyAsync(e =>
                e.ClassId == request.ClassId
                && e.StudentUserId == request.CurrentUserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended),
                cancellationToken);
            if (!enrolled)
                return ServiceResult<List<ClassAssignmentDto>>.Forbidden("Not enrolled in this class.");
        }

        var items = await db.ClassAssignments
            .Include(a => a.CreatedByTeacher)
            .Where(a => a.ClassId == request.ClassId)
            .OrderBy(a => a.DueAtUtc)
            .Select(a => AssignmentMap.ToDto(a))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassAssignmentDto>>.Ok(items);
    }
}


