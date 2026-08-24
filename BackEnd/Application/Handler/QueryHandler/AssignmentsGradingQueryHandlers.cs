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

public class GetAssignmentSubmissionsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetAssignmentSubmissionsQuery, ServiceResult<List<AssignmentSubmissionDto>>>
{
    public async Task<ServiceResult<List<AssignmentSubmissionDto>>> Handle(
        GetAssignmentSubmissionsQuery request,
        CancellationToken cancellationToken)
    {
        var assignment = await db.ClassAssignments
            .Include(a => a.Class)
            .FirstOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken);
        if (assignment is null)
            return ServiceResult<List<AssignmentSubmissionDto>>.NotFound("Assignment not found.");

        var auth = await AssignmentAuth.EnsureCanManageAsync(
            db, assignment.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<List<AssignmentSubmissionDto>>.Forbidden(auth);

        var items = await db.AssignmentSubmissions
            .Include(s => s.Student)
            .Include(s => s.GradedBy)
            .Where(s => s.AssignmentId == request.AssignmentId && s.Status != SubmissionStatus.Draft)
            .ToListAsync(cancellationToken);

        var ordered = items
            .OrderBy(s => s.Status == SubmissionStatus.Submitted ? 0 : 1)
            .ThenBy(s => s.SubmittedAt)
            .Select(SubmissionMap.ToDto)
            .ToList();

        return ServiceResult<List<AssignmentSubmissionDto>>.Ok(ordered);
    }
}


