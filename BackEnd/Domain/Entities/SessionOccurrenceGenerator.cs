using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Materializes recurring ClassSchedule rows into UTC occurrences for a forward window.
/// Schedule DayOfWeek + TimeOnly are interpreted as UTC wall-clock (P021 minimal; no HolidayCalendar).
/// </summary>
public static class SessionOccurrenceGenerator
{
    public readonly record struct PlannedSlot(
        int ClassId,
        int SourceScheduleId,
        DateTime StartsAtUtc,
        DateTime EndsAtUtc);

    public static IReadOnlyList<PlannedSlot> Plan(
        IEnumerable<ClassSchedule> schedules,
        DateOnly fromInclusiveUtc,
        int weeksAhead = 4)
    {
        if (weeksAhead < 1)
            throw new DomainException("Weeks ahead must be at least 1.");
        if (weeksAhead > 12)
            throw new DomainException("Weeks ahead cannot exceed 12.");

        var list = schedules?.Where(s => s is { IsDeleted: false }).ToList()
            ?? throw new DomainException("Schedules are required.");
        if (list.Count == 0)
            return Array.Empty<PlannedSlot>();

        var toExclusive = fromInclusiveUtc.AddDays(weeksAhead * 7);
        var planned = new List<PlannedSlot>();

        for (var day = fromInclusiveUtc; day < toExclusive; day = day.AddDays(1))
        {
            foreach (var schedule in list.Where(s => s.DayOfWeek == day.DayOfWeek))
            {
                var starts = DateTime.SpecifyKind(day.ToDateTime(schedule.StartTime), DateTimeKind.Utc);
                var ends = DateTime.SpecifyKind(day.ToDateTime(schedule.EndTime), DateTimeKind.Utc);
                if (ends <= starts)
                    throw new DomainException(
                        $"Invalid schedule {schedule.Id}: end must be after start when materializing.");

                planned.Add(new PlannedSlot(schedule.ClassId, schedule.Id, starts, ends));
            }
        }

        return planned
            .OrderBy(p => p.StartsAtUtc)
            .ThenBy(p => p.SourceScheduleId)
            .ToList();
    }
}
