using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Occurrences;

internal static class ClassOccurrenceMaterializer
{
    // All callers hold the database planning lock before loading class, term and schedules.
    public static async Task<ServiceResult<GenerateOccurrencesResultDto>> MaterializeAsync(
        IUnitOfWork db, CourseClass courseClass, IReadOnlyList<ClassSchedule> schedules,
        int weeksAhead, DateOnly? requestedStart, int? currentUserId, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fromDate = requestedStart ?? today;
        if (weeksAhead is < 1 or > 12 || fromDate < today || fromDate > DateOnly.MaxValue.AddDays(-84))
            return ServiceResult<GenerateOccurrencesResultDto>.Failed("Choose a non-past UTC start date and a window of 1 to 12 weeks.");
        var plannedCount = courseClass.PlannedSessionCount;
        var bounded = plannedCount.HasValue;
        if (bounded)
        {
            if (!courseClass.IsActive || courseClass.Term is null || courseClass.Term.Status == AcademicTermStatus.Closed)
                return ServiceResult<GenerateOccurrencesResultDto>.Conflict("Cannot generate sessions for an inactive class or closed term.");
            if (fromDate < courseClass.Term.StartDate)
                fromDate = courseClass.Term.StartDate;
            if (fromDate > courseClass.Term.EndDate || fromDate > DateOnly.MaxValue.AddDays(-84))
                return ServiceResult<GenerateOccurrencesResultDto>.Conflict("Generation start is outside the academic term.");
        }
        var toExclusive = fromDate.AddDays(weeksAhead * 7);
        if (bounded && courseClass.Term.EndDate < toExclusive.AddDays(-1))
            toExclusive = courseClass.Term.EndDate.AddDays(1);

        // The uniqueness index covers soft-deleted and cancelled rows too. Never recreate their timestamps,
        // never reuse their sequence numbers, and never mutate historical occurrences.
        var existing = await db.ClassSessionOccurrences.IgnoreQueryFilters()
            .Where(o => o.ClassId == courseClass.Id).AsNoTracking().ToListAsync(cancellationToken);
        var existingStarts = existing.Select(o => o.StartsAtUtc).ToHashSet();
        var counted = existing.Where(o => !o.IsDeleted && o.Status != OccurrenceStatus.Cancelled).ToList();
        var nonCancelled = counted.Count;
        var remaining = plannedCount.HasValue ? Math.Max(0, plannedCount.Value - nonCancelled) : int.MaxValue;
        var maxSeq = existing.Select(o => o.SequenceNo).DefaultIfEmpty(0).Max();

        IReadOnlyList<SessionOccurrenceGenerator.PlannedSlot> planned;
        try
        {
            planned = SessionOccurrenceGenerator.Plan(schedules, fromDate, weeksAhead);
        }
        catch (DomainException ex)
        {
            return ServiceResult<GenerateOccurrencesResultDto>.Failed(ex.Message);
        }
        var windowStart = DateTime.SpecifyKind(fromDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var windowEnd = DateTime.SpecifyKind(toExclusive.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var teacherBookings = new List<ClassSessionOccurrence>();
        if (bounded && remaining > 0 && courseClass.TeacherUserId is int teacherId)
            teacherBookings = await db.ClassSessionOccurrences.AsNoTracking()
                .Where(o => o.ClassId != courseClass.Id && o.Class.TeacherUserId == teacherId
                    && o.Status != OccurrenceStatus.Cancelled && o.StartsAtUtc < windowEnd && windowStart < o.EndsAtUtc)
                .ToListAsync(cancellationToken);

        var created = new List<ClassSessionOccurrence>();
        var skipped = 0;
        foreach (var slot in planned.Where(s => s.StartsAtUtc < windowEnd))
        {
            if (existingStarts.Contains(slot.StartsAtUtc))
            {
                skipped++;
                continue;
            }
            if (remaining == 0)
                continue;
            if (bounded)
            {
                if (courseClass.SessionDurationMinutes is int minutes && slot.EndsAtUtc - slot.StartsAtUtc != TimeSpan.FromMinutes(minutes))
                    return ServiceResult<GenerateOccurrencesResultDto>.Conflict("Weekly schedule duration must match the class session duration.");
                if (counted.Concat(created).Concat(teacherBookings).Any(o => o.StartsAtUtc < slot.EndsAtUtc && slot.StartsAtUtc < o.EndsAtUtc))
                    return ServiceResult<GenerateOccurrencesResultDto>.Conflict("A planned session overlaps an existing class or teacher session.");
            }
            // Stage every row in memory before attaching any; a rejected class cannot leak partial inserts
            // into a later successful class in generate-mine.
            try
            {
                var occurrence = ClassSessionOccurrence.Create(slot.ClassId, slot.StartsAtUtc,
                    slot.EndsAtUtc, checked(++maxSeq), slot.SourceScheduleId, currentUserId: currentUserId);
                created.Add(occurrence);
                existingStarts.Add(slot.StartsAtUtc);
                remaining--;
            }
            catch (DomainException ex)
            {
                return ServiceResult<GenerateOccurrencesResultDto>.Failed(ex.Message);
            }
            catch (OverflowException)
            {
                return ServiceResult<GenerateOccurrencesResultDto>.Conflict("Session sequence limit reached.");
            }
        }
        foreach (var occurrence in created)
            db.ClassSessionOccurrences.Add(occurrence);
        if (created.Count > 0)
            await db.SaveChangesAsync(cancellationToken);

        var allInWindow = existing.Where(o => !o.IsDeleted && o.StartsAtUtc >= windowStart && o.StartsAtUtc < windowEnd)
            .Concat(created).OrderBy(o => o.StartsAtUtc)
            .Select(o => OccurrenceMap.ToDto(o, courseClass.Title, deliveryMode: courseClass.DeliveryMode)).ToList();
        return ServiceResult<GenerateOccurrencesResultDto>.Ok(new GenerateOccurrencesResultDto(
            courseClass.Id, weeksAhead, fromDate, toExclusive, created.Count, skipped, allInWindow,
            plannedCount, bounded ? remaining : null, nonCancelled + created.Count));
    }
}

internal static class OccurrenceMap
{
    public static ClassSessionOccurrenceDto ToDto(
        ClassSessionOccurrence o,
        string? classTitle,
        int? liveSessionIdOverride = null,
        bool isLive = false,
        ClassDeliveryMode deliveryMode = ClassDeliveryMode.Online) => new(
        o.Id,
        o.ClassId,
        classTitle,
        o.StartsAtUtc,
        o.EndsAtUtc,
        o.SequenceNo,
        o.SourceScheduleId,
        o.Status.ToString(),
        liveSessionIdOverride ?? o.LiveSessionId,
        o.TitleOverride,
        o.IsMakeup,
        isLive,
        deliveryMode.ToString(),
        deliveryMode == ClassDeliveryMode.InPerson ? o.SourceSchedule?.RoomOrOnlineNote : null);
}


