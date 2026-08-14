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

public record GetMyAssignmentSubmissionQuery(int AssignmentId, int CurrentUserId)
    : IRequest<ServiceResult<MyAssignmentSubmissionDto>>;

public class GetMyAssignmentSubmissionQueryHandler(IAppDbContext db)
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

public record UpsertAssignmentSubmissionCommand(
    int AssignmentId,
    int CurrentUserId,
    string? BodyText,
    string? LinkUrl,
    string? NewFilePath,
    string? OriginalFileName,
    bool Submit)
    : IRequest<ServiceResult<AssignmentSubmissionDto>>;

public class UpsertAssignmentSubmissionCommandValidator : AbstractValidator<UpsertAssignmentSubmissionCommand>
{
    public UpsertAssignmentSubmissionCommandValidator()
    {
        RuleFor(x => x.AssignmentId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.BodyText).MaximumLength(AssignmentSubmission.BodyTextMaxLength);
        RuleFor(x => x.LinkUrl).MaximumLength(AssignmentSubmission.LinkUrlMaxLength);
        RuleFor(x => x.OriginalFileName).MaximumLength(AssignmentSubmission.OriginalFileNameMaxLength);
        RuleFor(x => x.NewFilePath).MaximumLength(AssignmentSubmission.FilePathMaxLength);
    }
}

public class UpsertAssignmentSubmissionCommandHandler(IAppDbContext db)
    : IRequestHandler<UpsertAssignmentSubmissionCommand, ServiceResult<AssignmentSubmissionDto>>
{
    public async Task<ServiceResult<AssignmentSubmissionDto>> Handle(
        UpsertAssignmentSubmissionCommand request,
        CancellationToken cancellationToken)
    {
        var access = await SubmissionAuth.EnsureEnrolledAsync(
            db, request.AssignmentId, request.CurrentUserId, requireActive: true, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<AssignmentSubmissionDto>.Failed(
                access.Error.Error ?? "Forbidden.", access.Error.StatusCode);

        var assignment = access.Assignment!;
        var entity = await db.AssignmentSubmissions
            .FirstOrDefaultAsync(s =>
                s.AssignmentId == request.AssignmentId && s.StudentUserId == request.CurrentUserId,
                cancellationToken);

        try
        {
            if (entity is null)
            {
                entity = AssignmentSubmission.CreateDraft(
                    request.AssignmentId,
                    request.CurrentUserId,
                    request.BodyText,
                    request.NewFilePath,
                    request.OriginalFileName,
                    request.LinkUrl,
                    request.CurrentUserId);
                db.AssignmentSubmissions.Add(entity);
            }
            else
            {
                entity.UpdateDraft(
                    request.BodyText,
                    request.NewFilePath,
                    request.OriginalFileName,
                    request.LinkUrl,
                    request.CurrentUserId);
            }

            if (request.Submit)
                entity.Submit(
                    assignment.SubmissionType,
                    assignment.DueAtUtc,
                    assignment.AllowLate,
                    request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<AssignmentSubmissionDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<AssignmentSubmissionDto>.Ok(SubmissionMap.ToDto(entity));
    }
}

internal static class SubmissionAuth
{
    public sealed record Access(ServiceResult<MyAssignmentSubmissionDto>? Error, ClassAssignment? Assignment);

    public static async Task<Access> EnsureEnrolledAsync(
        IAppDbContext db,
        int assignmentId,
        int currentUserId,
        bool requireActive,
        CancellationToken cancellationToken)
    {
        var assignment = await db.ClassAssignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken);
        if (assignment is null)
            return new Access(ServiceResult<MyAssignmentSubmissionDto>.NotFound("Assignment not found."), null);

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return new Access(ServiceResult<MyAssignmentSubmissionDto>.NotFound("User not found."), null);

        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return new Access(
                ServiceResult<MyAssignmentSubmissionDto>.Forbidden("Only enrolled students can submit."),
                null);

        var enrollment = await db.ClassEnrollments
            .FirstOrDefaultAsync(e =>
                e.ClassId == assignment.ClassId && e.StudentUserId == currentUserId,
                cancellationToken);
        if (enrollment is null)
            return new Access(
                ServiceResult<MyAssignmentSubmissionDto>.Forbidden("Not enrolled in this class."),
                null);

        if (requireActive && enrollment.Status != EnrollmentStatus.Active)
            return new Access(
                ServiceResult<MyAssignmentSubmissionDto>.Forbidden("Only active enrollment can submit."),
                null);

        if (!requireActive
            && enrollment.Status is not (EnrollmentStatus.Active
                or EnrollmentStatus.PendingPayment
                or EnrollmentStatus.Suspended))
        {
            return new Access(
                ServiceResult<MyAssignmentSubmissionDto>.Forbidden("Not enrolled in this class."),
                null);
        }

        return new Access(null, assignment);
    }
}

internal static class SubmissionMap
{
    public static AssignmentSubmissionDto ToDto(AssignmentSubmission s) => new(
        s.Id,
        s.AssignmentId,
        s.StudentUserId,
        s.Student?.FullName ?? string.Empty,
        s.Status,
        s.SubmittedAt,
        s.IsLate,
        s.BodyText,
        s.FilePath,
        s.OriginalFileName,
        s.LinkUrl,
        s.Score,
        s.Feedback,
        s.GradedByUserId,
        s.GradedBy?.FullName,
        s.GradedAt,
        s.RubricContent,
        s.RubricOrganization,
        s.RubricLanguage);
}
