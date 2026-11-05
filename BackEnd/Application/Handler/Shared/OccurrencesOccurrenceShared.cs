using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Occurrences;

internal static class ClassOccurrenceMaterializer
{
    public static async Task<ServiceResult<GenerateOccurrencesResultDto>> MaterializeAsync(
        IUnitOfWork db,
        CourseClass courseClass,
        IReadOnlyList<ClassSchedule> schedules,
        int weeksAhead,
        int? currentUserId,
        CancellationToken cancellationToken)
    {
        var fromDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var toExclusive = fromDate.AddDays(weeksAhead * 7);

        if (schedules.Count == 0)
        {
            return ServiceResult<GenerateOccurrencesResultDto>.Ok(new GenerateOccurrencesResultDto(
                courseClass.Id, weeksAhead, fromDate, toExclusive, 0, 0, []));
        }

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

        var existing = await db.ClassSessionOccurrences
            .Where(o => o.ClassId == courseClass.Id
                        && o.StartsAtUtc >= windowStart
                        && o.StartsAtUtc < windowEnd)
            .ToListAsync(cancellationToken);
        var existingStarts = existing.Select(o => o.StartsAtUtc).ToHashSet();

        var maxSeq = await db.ClassSessionOccurrences
            .Where(o => o.ClassId == courseClass.Id)
            .Select(o => (int?)o.SequenceNo)
            .MaxAsync(cancellationToken) ?? 0;

        var created = new List<ClassSessionOccurrence>();
        var skipped = 0;
        foreach (var slot in planned)
        {
            if (existingStarts.Contains(slot.StartsAtUtc))
            {
                skipped++;
                continue;
            }

            maxSeq++;
            ClassSessionOccurrence occurrence;
            try
            {
                occurrence = ClassSessionOccurrence.Create(
                    slot.ClassId,
                    slot.StartsAtUtc,
                    slot.EndsAtUtc,
                    maxSeq,
                    slot.SourceScheduleId,
                    currentUserId: currentUserId);
            }
            catch (DomainException ex)
            {
                return ServiceResult<GenerateOccurrencesResultDto>.Failed(ex.Message);
            }

            db.ClassSessionOccurrences.Add(occurrence);
            created.Add(occurrence);
            existingStarts.Add(slot.StartsAtUtc);
        }

        if (created.Count > 0)
            await db.SaveChangesAsync(cancellationToken);

        var allInWindow = existing
            .Concat(created)
            .OrderBy(o => o.StartsAtUtc)
            .Select(o => OccurrenceMap.ToDto(o, courseClass.Title, deliveryMode: courseClass.DeliveryMode))
            .ToList();

        return ServiceResult<GenerateOccurrencesResultDto>.Ok(new GenerateOccurrencesResultDto(
            courseClass.Id,
            weeksAhead,
            fromDate,
            toExclusive,
            created.Count,
            skipped,
            allInWindow));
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


