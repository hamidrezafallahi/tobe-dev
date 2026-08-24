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

public class GetMyAssignmentSubmissionQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetMyAssignmentSubmissionQuery, ServiceResult<MyAssignmentSubmissionDto>>
{
    public async Task<ServiceResult<MyAssignmentSubmissionDto>> Handle(
        GetMyAssignmentSubmissionQuery request,
        CancellationToken cancellationToken)
    {
        var access = await SubmissionAuth.EnsureEnrolledAsync(
            db, request.AssignmentId, request.CurrentUserId, requireActive: false, cancellationToken);
        if (access.Error is not null)
            return access.Error;

        var entity = await db.AssignmentSubmissions
            .Include(s => s.Student)
            .Include(s => s.GradedBy)
            .FirstOrDefaultAsync(s =>
                s.AssignmentId == request.AssignmentId && s.StudentUserId == request.CurrentUserId,
                cancellationToken);

        if (entity is null)
            return ServiceResult<MyAssignmentSubmissionDto>.Ok(new MyAssignmentSubmissionDto(false, null));

        return ServiceResult<MyAssignmentSubmissionDto>.Ok(
            new MyAssignmentSubmissionDto(true, SubmissionMap.ToDto(entity)));
    }
}


