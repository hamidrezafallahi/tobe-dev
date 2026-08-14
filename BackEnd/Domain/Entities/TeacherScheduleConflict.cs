namespace LanguageInstitute.Domain.Entities;

/// <summary>P026 — weekly slot overlap for the same teacher (INV-10 adjacent to EndTime &gt; StartTime).</summary>
public static class TeacherScheduleConflict
{
    public static bool Overlaps(
        DayOfWeek dayA,
        TimeOnly startA,
        TimeOnly endA,
        DayOfWeek dayB,
        TimeOnly startB,
        TimeOnly endB)
        => dayA == dayB && startA < endB && startB < endA;
}
