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

public class UpsertAssignmentSubmissionCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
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
        if (request.Submit)
        {
            var details = await db.ClassAssignments.Where(a => a.Id == request.AssignmentId)
                .Select(a => new { a.Class })
                .FirstAsync(cancellationToken);
            var studentName = await db.Users.Where(u => u.Id == request.CurrentUserId)
                .Select(u => (u.FirstName + " " + u.LastName))
                .FirstAsync(cancellationToken);
            await notifier.AssignmentSubmittedAsync(entity, assignment, details.Class, studentName);
        }

        return ServiceResult<AssignmentSubmissionDto>.Ok(SubmissionMap.ToDto(entity));
    }
}


