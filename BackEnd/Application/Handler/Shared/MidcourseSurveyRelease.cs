using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Surveys;

internal static class MidcourseSurveyRelease
{
    public static async Task<bool> IsDueAsync(IUnitOfWork db, int classId, DateTime now, CancellationToken ct)
    {
        var closedRooms = db.LiveSessions.Where(room => room.Status == LiveSessionStatus.Closed);
        var progress = await db.ClassSessionOccurrences
            .Where(item => item.ClassId == classId && item.Status != OccurrenceStatus.Cancelled)
            .GroupBy(item => item.ClassId)
            .Select(items => new
            {
                Total = items.Count(),
                Completed = items.Count(item => item.Status == OccurrenceStatus.Completed ||
                    (item.LiveSessionId != null && closedRooms.Any(room => room.Id == item.LiveSessionId)) ||
                    (item.Class.DeliveryMode == ClassDeliveryMode.InPerson && item.EndsAtUtc <= now &&
                        item.AttendanceRecords.Any(record => record.Status == AttendanceStatus.Present ||
                            record.Status == AttendanceStatus.Late)))
            }).SingleOrDefaultAsync(ct);
        return progress is not null && progress.Completed >= (progress.Total + 1) / 2;
    }

    public static async Task<bool> OpenAsync(IUnitOfWork db, MidcourseSurvey survey, DateTime now, CancellationToken ct)
    {
        if (survey.OpenedAtUtc is not null)
            return true;
        if (!await IsDueAsync(db, survey.ClassId, now, ct))
            return false;
        survey.Open(now);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException ex)
        {
            await ex.Entries.Single().ReloadAsync(ct);
            return survey.OpenedAtUtc is not null;
        }
        return true;
    }

    public static async Task TryNotifyAsync(IUnitOfWork db, UserNotifier notifier, int classId, DateTime now, CancellationToken ct)
    {
        var survey = await db.MidcourseSurveys.SingleOrDefaultAsync(s => s.ClassId == classId, ct);
        if (survey is null || !await OpenAsync(db, survey, now, ct))
            return;
        var recipients = await notifier.ClassStudentsAsync(classId, activeOnly: true);
        await notifier.SendAsync(recipients, new NotificationDraft(InAppNotification.TemplateMidcourseSurvey, "نظرسنجی میان‌دوره",
            "لطفاً در نظرسنجی کلاس شرکت کنید.", InAppNotification.EntityMidcourseSurvey, survey.Id,
            $"/dashboard/classes/{classId}/survey"));
    }

    public static async Task<bool> BlocksJoinAsync(IUnitOfWork db, int classId, int studentId, CancellationToken ct)
    {
        var survey = await db.MidcourseSurveys.AsNoTracking()
            .SingleOrDefaultAsync(s => s.ClassId == classId && s.Required, ct);
        if (survey is null || await db.SurveySubmissions.AnyAsync(s => s.SurveyId == survey.Id && s.StudentId == studentId, ct))
            return false;
        return survey.OpenedAtUtc is not null || await IsDueAsync(db, classId, DateTime.UtcNow, ct);
    }
}
