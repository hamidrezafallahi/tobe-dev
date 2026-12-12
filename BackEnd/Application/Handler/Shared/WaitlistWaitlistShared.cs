using System.Text.Json;
using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Application.Features.Classes;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Waitlist;

internal static class WaitlistService
{
    public static async Task<int> NextPositionAsync(
        IUnitOfWork db,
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
        IUnitOfWork db,
        int classId,
        CancellationToken cancellationToken,
        INotificationQueue? queue = null)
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
        await TryOfferNextAsync(db, classId, cancellationToken, queue);
    }

    public static async Task TryOfferNextAsync(
        IUnitOfWork db,
        int classId,
        CancellationToken cancellationToken,
        INotificationQueue? queue = null)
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
        await NotifyWaitlistOfferedAsync(db, next, courseClass, queue, cancellationToken);
    }

    private static async Task NotifyWaitlistOfferedAsync(
        IUnitOfWork db,
        WaitlistEntry entry,
        CourseClass courseClass,
        INotificationQueue? queue,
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
            expiresAt = entry.ExpiresAt,
            url = "/dashboard"
        });
        var title = $"پیشنهاد ثبت‌نام: {courseClass.Title}";
        var body = entry.ExpiresAt is DateTime expires
            ? $"تا {NotificationText.When(expires)} فرصت پذیرش دارید."
            : "این پیشنهاد مدت محدودی معتبر است.";
        try
        {
            db.InAppNotifications.Add(InAppNotification.CreateInApp(
                entry.StudentUserId,
                InAppNotification.TemplateWaitlistOffered,
                title,
                body,
                InAppNotification.EntityWaitlistEntry,
                entry.Id,
                payload));
            await db.SaveChangesAsync(cancellationToken);
            queue?.Enqueue(new UserNotificationMessage(
                [entry.StudentUserId], title, body, "/dashboard", $"waitlist-{entry.Id}",
                Urgent: true,
                RelatedEntityType: InAppNotification.EntityWaitlistEntry,
                RelatedEntityId: entry.Id));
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
        string? studentEmail) => new(
        w.Id,
        w.ClassId,
        classTitle,
        w.StudentUserId,
        studentName,
        studentEmail ?? "",
        w.Position,
        w.Status.ToString(),
        w.QueuedAt,
        w.OfferedAt,
        w.ExpiresAt);
}


