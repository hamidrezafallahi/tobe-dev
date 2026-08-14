using Common;
using LanguageInstitute.Application.Common.Authorization;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Assignments;

public record GetHomeworkInboxQuery(int CurrentUserId) : IRequest<ServiceResult<HomeworkInboxDto>>;

public class GetHomeworkInboxQueryHandler(IAppDbContext db)
    : IRequestHandler<GetHomeworkInboxQuery, ServiceResult<HomeworkInboxDto>>
{
    public async Task<ServiceResult<HomeworkInboxDto>> Handle(
        GetHomeworkInboxQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<HomeworkInboxDto>.NotFound("User not found.");
        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<HomeworkInboxDto>.Forbidden("Only students can view the homework inbox.");

        var classIds = await ClassContentAccess.GetStudentViewerClassIdsAsync(
            db, request.CurrentUserId, cancellationToken);
        if (classIds.Count == 0)
            return ServiceResult<HomeworkInboxDto>.Ok(new HomeworkInboxDto([], []));

        var assignments = await db.ClassAssignments
            .Include(a => a.Class)
            .Where(a => classIds.Contains(a.ClassId))
            .ToListAsync(cancellationToken);

        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = assignmentIds.Count == 0
            ? []
            : await db.AssignmentSubmissions
                .Where(s => assignmentIds.Contains(s.AssignmentId)
                    && s.StudentUserId == request.CurrentUserId)
                .Select(s => new { s.AssignmentId, s.Status, s.Score })
                .ToListAsync(cancellationToken);
        var byAssignment = submissions.ToDictionary(s => s.AssignmentId);

        var now = DateTime.UtcNow;
        var items = assignments.Select(a =>
        {
            byAssignment.TryGetValue(a.Id, out var submission);
            return new
            {
                Item = new HomeworkInboxItemDto(
                    a.Id,
                    a.ClassId,
                    a.Class.Title,
                    a.Title,
                    a.DueAtUtc,
                    a.MaxScore,
                    a.AllowLate,
                    a.SubmissionType,
                    submission?.Status,
                    submission?.Score),
                IsOpen = a.DueAtUtc >= now
            };
        }).ToList();

        var open = items.Where(x => x.IsOpen).OrderBy(x => x.Item.DueAtUtc).Select(x => x.Item).ToList();
        var past = items.Where(x => !x.IsOpen).OrderByDescending(x => x.Item.DueAtUtc).Select(x => x.Item).ToList();
        return ServiceResult<HomeworkInboxDto>.Ok(new HomeworkInboxDto(open, past));
    }
}
