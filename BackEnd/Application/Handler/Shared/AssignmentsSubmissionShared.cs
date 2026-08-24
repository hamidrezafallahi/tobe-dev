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

internal static class SubmissionAuth
{
    public sealed record Access(ServiceResult<MyAssignmentSubmissionDto>? Error, ClassAssignment? Assignment);

    public static async Task<Access> EnsureEnrolledAsync(
        IUnitOfWork db,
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


