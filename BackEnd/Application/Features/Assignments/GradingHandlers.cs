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

public record GetAssignmentSubmissionsQuery(int AssignmentId, int CurrentUserId)
    : IRequest<ServiceResult<List<AssignmentSubmissionDto>>>;

public class GetAssignmentSubmissionsQueryHandler(IAppDbContext db)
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

public record GradeAssignmentSubmissionCommand(
    int AssignmentId,
    int SubmissionId,
    int Score,
    string? Feedback,
    int? RubricContent,
    int? RubricOrganization,
    int? RubricLanguage,
    int CurrentUserId)
    : IRequest<ServiceResult<AssignmentSubmissionDto>>;

public class GradeAssignmentSubmissionCommandValidator : AbstractValidator<GradeAssignmentSubmissionCommand>
{
    public GradeAssignmentSubmissionCommandValidator()
    {
        RuleFor(x => x.AssignmentId).GreaterThan(0);
        RuleFor(x => x.SubmissionId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Score).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Feedback).MaximumLength(AssignmentSubmission.FeedbackMaxLength);
    }
}

public class GradeAssignmentSubmissionCommandHandler(IAppDbContext db, IAuditLogWriter auditLog)
    : IRequestHandler<GradeAssignmentSubmissionCommand, ServiceResult<AssignmentSubmissionDto>>
{
    public async Task<ServiceResult<AssignmentSubmissionDto>> Handle(
        GradeAssignmentSubmissionCommand request,
        CancellationToken cancellationToken)
    {
        var assignment = await db.ClassAssignments
            .Include(a => a.Class)
            .FirstOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken);
        if (assignment is null)
            return ServiceResult<AssignmentSubmissionDto>.NotFound("Assignment not found.");

        var auth = await AssignmentAuth.EnsureCanManageAsync(
            db, assignment.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<AssignmentSubmissionDto>.Forbidden(auth);

        var entity = await db.AssignmentSubmissions
            .Include(s => s.Student)
            .Include(s => s.GradedBy)
            .FirstOrDefaultAsync(s =>
                s.Id == request.SubmissionId && s.AssignmentId == request.AssignmentId,
                cancellationToken);
        if (entity is null)
            return ServiceResult<AssignmentSubmissionDto>.NotFound("Submission not found.");

        var before = new
        {
            entity.Score,
            entity.Feedback,
            Status = entity.Status.ToString()
        };

        try
        {
            entity.Grade(
                request.Score,
                assignment.MaxScore,
                request.Feedback,
                request.CurrentUserId,
                request.RubricContent,
                request.RubricOrganization,
                request.RubricLanguage,
                request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<AssignmentSubmissionDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);

        await auditLog.WriteAsync(
            AuditActions.GradeChanged,
            AuditEntityTypes.AssignmentSubmission,
            entity.Id,
            request.CurrentUserId,
            before,
            after: new
            {
                entity.Score,
                entity.Feedback,
                Status = entity.Status.ToString(),
                entity.AssignmentId,
                entity.StudentUserId
            },
            cancellationToken);

        var grader = await db.Users.FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        return ServiceResult<AssignmentSubmissionDto>.Ok(new AssignmentSubmissionDto(
            entity.Id,
            entity.AssignmentId,
            entity.StudentUserId,
            entity.Student?.FullName ?? string.Empty,
            entity.Status,
            entity.SubmittedAt,
            entity.IsLate,
            entity.BodyText,
            entity.FilePath,
            entity.OriginalFileName,
            entity.LinkUrl,
            entity.Score,
            entity.Feedback,
            entity.GradedByUserId,
            grader?.FullName,
            entity.GradedAt,
            entity.RubricContent,
            entity.RubricOrganization,
            entity.RubricLanguage));
    }
}
