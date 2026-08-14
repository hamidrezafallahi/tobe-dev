using System.Text.Json;
using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Classes;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Waitlist;

public record JoinClassWaitlistCommand(int ClassId, int StudentUserId, int? CurrentUserId)
    : IRequest<ServiceResult<WaitlistEntryDto>>;

public class JoinClassWaitlistCommandValidator : AbstractValidator<JoinClassWaitlistCommand>
{
    public JoinClassWaitlistCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.StudentUserId).GreaterThan(0);
    }
}

public class JoinClassWaitlistCommandHandler(IAppDbContext db)
    : IRequestHandler<JoinClassWaitlistCommand, ServiceResult<WaitlistEntryDto>>
{
    public async Task<ServiceResult<WaitlistEntryDto>> Handle(
        JoinClassWaitlistCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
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
        catch (DbUpdateException)
        {
            return ServiceResult<WaitlistEntryDto>.Conflict("Student is already on the waitlist.");
        }

        return ServiceResult<WaitlistEntryDto>.Ok(
            WaitlistMap.ToDto(entry, courseClass.Title, student.FullName, student.Email));
    }
}

public record GetClassWaitlistQuery(int ClassId) : IRequest<ServiceResult<List<WaitlistEntryDto>>>;

public class GetClassWaitlistQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassWaitlistQuery, ServiceResult<List<WaitlistEntryDto>>>
{
    public async Task<ServiceResult<List<WaitlistEntryDto>>> Handle(
        GetClassWaitlistQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<WaitlistEntryDto>>.NotFound("Class not found.");

        await WaitlistService.ExpireOffersAsync(db, request.ClassId, cancellationToken);

        var items = await db.WaitlistEntries
            .Include(w => w.Student)
            .Where(w => w.ClassId == request.ClassId
                && w.Status != WaitlistStatus.Cancelled
                && w.Status != WaitlistStatus.Accepted)
            .OrderBy(w => w.Position)
            .ThenBy(w => w.QueuedAt)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<WaitlistEntryDto>>.Ok(
            items.Select(w => WaitlistMap.ToDto(w, courseClass.Title)).ToList());
    }
}

public record GetMyWaitlistQuery(int UserId) : IRequest<ServiceResult<List<WaitlistEntryDto>>>;

public class GetMyWaitlistQueryHandler(IAppDbContext db)
    : IRequestHandler<GetMyWaitlistQuery, ServiceResult<List<WaitlistEntryDto>>>
{
    public async Task<ServiceResult<List<WaitlistEntryDto>>> Handle(
        GetMyWaitlistQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<WaitlistEntryDto>>.NotFound("User not found.");
        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<List<WaitlistEntryDto>>.Forbidden("Only students have a personal waitlist.");

        var classIds = await db.WaitlistEntries
            .Where(w => w.StudentUserId == request.UserId
                && (w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered))
            .Select(w => w.ClassId)
            .Distinct()
            .ToListAsync(cancellationToken);
        foreach (var classId in classIds)
            await WaitlistService.ExpireOffersAsync(db, classId, cancellationToken);

        var items = await db.WaitlistEntries
            .Include(w => w.Class)
            .Where(w => w.StudentUserId == request.UserId
                && (w.Status == WaitlistStatus.Waiting
                    || w.Status == WaitlistStatus.Offered
                    || w.Status == WaitlistStatus.Expired))
            .OrderByDescending(w => w.QueuedAt)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<WaitlistEntryDto>>.Ok(
            items.Select(w => WaitlistMap.ToDto(w, w.Class?.Title)).ToList());
    }
}

public record AcceptWaitlistOfferCommand(int WaitlistEntryId, int UserId)
    : IRequest<ServiceResult<ClassEnrollmentDto>>;

public class AcceptWaitlistOfferCommandHandler(IAppDbContext db)
    : IRequestHandler<AcceptWaitlistOfferCommand, ServiceResult<ClassEnrollmentDto>>
{
    public async Task<ServiceResult<ClassEnrollmentDto>> Handle(
        AcceptWaitlistOfferCommand request,
        CancellationToken cancellationToken)
    {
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

        await WaitlistService.ExpireOffersAsync(db, entry.ClassId, cancellationToken);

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

        return ServiceResult<ClassEnrollmentDto>.Ok(
            EnrollmentMap.ToDto(enrollment, entry.Student.FullName, entry.Student.Email));
    }
}

public record CancelWaitlistEntryCommand(int WaitlistEntryId, int? CurrentUserId, bool IsStaff)
    : IRequest<ServiceResult<WaitlistEntryDto>>;

public class CancelWaitlistEntryCommandHandler(IAppDbContext db)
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
            await WaitlistService.TryOfferNextAsync(db, entry.ClassId, cancellationToken);

        return ServiceResult<WaitlistEntryDto>.Ok(WaitlistMap.ToDto(entry, entry.Class.Title));
    }
}

internal static class WaitlistService
{
    public static async Task<int> NextPositionAsync(
        IAppDbContext db,
        int classId,
        CancellationToken cancellationToken)
    {
        var max = await db.WaitlistEntries
            .Where(w => w.ClassId == classId && w.Status == WaitlistStatus.Waiting)
            .Select(w => (int?)w.Position)
            .MaxAsync(cancellationToken) ?? 0;
        return max + 1;
    }

    public static async Task ExpireOffersAsync(
        IAppDbContext db,
        int classId,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var expired = await db.WaitlistEntries
            .Where(w => w.ClassId == classId
                && w.Status == WaitlistStatus.Offered
                && w.ExpiresAt != null
                && w.ExpiresAt <= now)
            .ToListAsync(cancellationToken);
        if (expired.Count == 0)
            return;

        foreach (var entry in expired)
        {
            try { entry.Expire(); }
            catch (DomainException) { /* skip */ }
        }

        await db.SaveChangesAsync(cancellationToken);
        await TryOfferNextAsync(db, classId, cancellationToken);
    }

    public static async Task TryOfferNextAsync(
        IAppDbContext db,
        int classId,
        CancellationToken cancellationToken)
    {
        await ExpireOffersAsync(db, classId, cancellationToken);

        var courseClass = await db.CourseClasses
            .Include(c => c.Term)
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == classId, cancellationToken);
        if (courseClass is null || courseClass.Term.Status == AcademicTermStatus.Closed)
            return;

        var activeCount = courseClass.Enrollments.Count(e => e.CountsTowardCapacity);
        if (activeCount >= courseClass.Capacity)
            return;

        var hasOpenOffer = await db.WaitlistEntries.AnyAsync(
            w => w.ClassId == classId && w.Status == WaitlistStatus.Offered, cancellationToken);
        if (hasOpenOffer)
            return;

        var next = await db.WaitlistEntries
            .Include(w => w.Student)
            .Where(w => w.ClassId == classId && w.Status == WaitlistStatus.Waiting)
            .OrderBy(w => w.Position)
            .ThenBy(w => w.QueuedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (next is null)
            return;

        var expiresAt = DateTime.UtcNow.AddHours(WaitlistEntry.OfferTtlHours);
        try
        {
            next.Offer(expiresAt);
        }
        catch (DomainException)
        {
            return;
        }

        await db.SaveChangesAsync(cancellationToken);
        await NotifyWaitlistOfferedAsync(db, next, courseClass, cancellationToken);
    }

    private static async Task NotifyWaitlistOfferedAsync(
        IAppDbContext db,
        WaitlistEntry entry,
        CourseClass courseClass,
        CancellationToken cancellationToken)
    {
        var exists = await db.InAppNotifications.AnyAsync(
            n => n.UserId == entry.StudentUserId
                && n.TemplateKey == InAppNotification.TemplateWaitlistOffered
                && n.RelatedEntityType == InAppNotification.EntityWaitlistEntry
                && n.RelatedEntityId == entry.Id,
            cancellationToken);
        if (exists)
            return;

        var payload = JsonSerializer.Serialize(new
        {
            classId = entry.ClassId,
            waitlistEntryId = entry.Id,
            expiresAt = entry.ExpiresAt
        });
        var body = $"تا {entry.ExpiresAt:yyyy-MM-dd HH:mm} UTC فرصت پذیرش دارید.";
        try
        {
            db.InAppNotifications.Add(InAppNotification.CreateInApp(
                entry.StudentUserId,
                InAppNotification.TemplateWaitlistOffered,
                $"پیشنهاد ثبت‌نام: {courseClass.Title}",
                body,
                InAppNotification.EntityWaitlistEntry,
                entry.Id,
                payload));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DomainException)
        {
            // notification is best-effort
        }
    }

    public static bool FreesCapacity(EnrollmentTransitionAction action) =>
        action is EnrollmentTransitionAction.Drop
            or EnrollmentTransitionAction.Complete
            or EnrollmentTransitionAction.Suspend;
}

internal static class WaitlistMap
{
    public static WaitlistEntryDto ToDto(WaitlistEntry w, string? classTitle) => new(
        w.Id,
        w.ClassId,
        classTitle ?? w.Class?.Title,
        w.StudentUserId,
        w.Student?.FullName,
        w.Student?.Email,
        w.Position,
        w.Status.ToString(),
        w.QueuedAt,
        w.OfferedAt,
        w.ExpiresAt);

    public static WaitlistEntryDto ToDto(
        WaitlistEntry w,
        string? classTitle,
        string studentName,
        string studentEmail) => new(
        w.Id,
        w.ClassId,
        classTitle,
        w.StudentUserId,
        studentName,
        studentEmail,
        w.Position,
        w.Status.ToString(),
        w.QueuedAt,
        w.OfferedAt,
        w.ExpiresAt);
}
