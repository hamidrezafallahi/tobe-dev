using System.Text.Json;
using Common;
using FluentValidation;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Classes;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Waitlist;

public class JoinClassWaitlistCommandValidator : AbstractValidator<JoinClassWaitlistCommand>
{
    public JoinClassWaitlistCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.StudentUserId).GreaterThan(0);
    }
}

public class JoinClassWaitlistCommandHandler(IUnitOfWork db)
    : IRequestHandler<JoinClassWaitlistCommand, ServiceResult<WaitlistEntryDto>>
{
    public async Task<ServiceResult<WaitlistEntryDto>> Handle(
        JoinClassWaitlistCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.Classes
            .Include(c => c.Term)
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<WaitlistEntryDto>.NotFound("Class not found.");
        if (courseClass.Term.Status == AcademicTermStatus.Closed)
            return ServiceResult<WaitlistEntryDto>.Conflict("Cannot join waitlist for a closed term.");

        var student = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.StudentUserId, cancellationToken);
        if (student is null || student.Role.Name != RoleNames.Student)
            return ServiceResult<WaitlistEntryDto>.Failed("Student user is invalid.");

        if (courseClass.Enrollments.Any(e => !e.IsDeleted && e.StudentUserId == request.StudentUserId))
            return ServiceResult<WaitlistEntryDto>.Conflict("Student is already enrolled.");

        var activeCount = courseClass.Enrollments.Count(e => e.CountsTowardCapacity);
        if (activeCount < courseClass.Capacity)
            return ServiceResult<WaitlistEntryDto>.Conflict("Class is not at capacity; enroll directly.");

        var existing = await db.WaitlistEntries
            .Include(w => w.Student)
            .FirstOrDefaultAsync(w => w.ClassId == request.ClassId && w.StudentUserId == request.StudentUserId,
                cancellationToken);
        if (existing is not null)
        {
            if (existing.IsOpen)
                return ServiceResult<WaitlistEntryDto>.Conflict("Student is already on the waitlist.");
            if (existing.Status is WaitlistStatus.Accepted)
                return ServiceResult<WaitlistEntryDto>.Conflict("Student already accepted a waitlist offer.");

            var position = await WaitlistService.NextPositionAsync(db, request.ClassId, cancellationToken);
            existing.Requeue(position, request.CurrentUserId);
            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<WaitlistEntryDto>.Ok(WaitlistMap.ToDto(existing, courseClass.Title));
        }

        var nextPosition = await WaitlistService.NextPositionAsync(db, request.ClassId, cancellationToken);
        WaitlistEntry entry;
        try
        {
            entry = WaitlistEntry.Join(request.ClassId, request.StudentUserId, nextPosition, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<WaitlistEntryDto>.Failed(ex.Message);
        }

        db.WaitlistEntries.Add(entry);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return ServiceResult<WaitlistEntryDto>.Conflict("Student is already on the waitlist.");
        }

        return ServiceResult<WaitlistEntryDto>.Ok(
            WaitlistMap.ToDto(entry, courseClass.Title, student.FullName, student.Email));
    }
}

public class AcceptWaitlistOfferCommandHandler(
    IUnitOfWork db,
    IClassPlanningWriteScope writes,
    INotificationQueue queue,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<AcceptWaitlistOfferCommand, ServiceResult<ClassEnrollmentDto>>
{
    public async Task<ServiceResult<ClassEnrollmentDto>> Handle(
        AcceptWaitlistOfferCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var entry = await db.WaitlistEntries
            .Include(w => w.Class)
            .ThenInclude(c => c.Enrollments)
            .Include(w => w.Class.Term)
            .Include(w => w.Student)
            .FirstOrDefaultAsync(w => w.Id == request.WaitlistEntryId, cancellationToken);
        if (entry is null)
            return ServiceResult<ClassEnrollmentDto>.NotFound("Waitlist entry not found.");
        if (entry.StudentUserId != request.UserId)
            return ServiceResult<ClassEnrollmentDto>.Forbidden("This offer belongs to another student.");

        await WaitlistService.ExpireOffersAsync(db, entry.ClassId, cancellationToken, queue);

        entry = await db.WaitlistEntries
            .Include(w => w.Class)
            .ThenInclude(c => c.Enrollments)
            .Include(w => w.Class.Term)
            .Include(w => w.Student)
            .FirstOrDefaultAsync(w => w.Id == request.WaitlistEntryId, cancellationToken);
        if (entry is null)
            return ServiceResult<ClassEnrollmentDto>.NotFound("Waitlist entry not found.");

        if (entry.Class.Term.Status == AcademicTermStatus.Closed)
            return ServiceResult<ClassEnrollmentDto>.Conflict("Class term is closed.");

        if (entry.Class.Enrollments.Any(e => !e.IsDeleted && e.StudentUserId == entry.StudentUserId))
            return ServiceResult<ClassEnrollmentDto>.Conflict("Student is already enrolled.");

        var activeCount = entry.Class.Enrollments.Count(e => e.CountsTowardCapacity);
        if (activeCount >= entry.Class.Capacity)
            return ServiceResult<ClassEnrollmentDto>.Conflict("Class is at capacity.");

        try
        {
            entry.Accept(request.UserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassEnrollmentDto>.Conflict(ex.Message);
        }

        ClassEnrollment enrollment;
        try
        {
            enrollment = ClassEnrollment.Create(
                entry.ClassId, entry.StudentUserId, request.UserId, EnrollmentStatus.Active,
                "Accepted waitlist offer");
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassEnrollmentDto>.Failed(ex.Message);
        }

        db.ClassEnrollments.Add(enrollment);
        await db.SaveChangesAsync(cancellationToken);

        await notifier.WaitlistAcceptedAsync(enrollment, entry.Class, (entry.Student.FirstName + " " + entry.Student.LastName));

        await tx.CommitAsync(cancellationToken);
        return ServiceResult<ClassEnrollmentDto>.Ok(
            EnrollmentMap.ToDto(enrollment, (entry.Student.FirstName + " " + entry.Student.LastName), entry.Student.Email));
    }
}

public class CancelWaitlistEntryCommandHandler(IUnitOfWork db, INotificationQueue queue)
    : IRequestHandler<CancelWaitlistEntryCommand, ServiceResult<WaitlistEntryDto>>
{
    public async Task<ServiceResult<WaitlistEntryDto>> Handle(
        CancelWaitlistEntryCommand request,
        CancellationToken cancellationToken)
    {
        var entry = await db.WaitlistEntries
            .Include(w => w.Class)
            .Include(w => w.Student)
            .FirstOrDefaultAsync(w => w.Id == request.WaitlistEntryId, cancellationToken);
        if (entry is null)
            return ServiceResult<WaitlistEntryDto>.NotFound("Waitlist entry not found.");

        if (!request.IsStaff && entry.StudentUserId != request.CurrentUserId)
            return ServiceResult<WaitlistEntryDto>.Forbidden("Cannot cancel another student's waitlist entry.");

        var wasOffered = entry.Status == WaitlistStatus.Offered;
        try
        {
            entry.Cancel(request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<WaitlistEntryDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);

        if (wasOffered)
            await WaitlistService.TryOfferNextAsync(db, entry.ClassId, cancellationToken, queue);

        return ServiceResult<WaitlistEntryDto>.Ok(WaitlistMap.ToDto(entry, entry.Class.Title));
    }
}


