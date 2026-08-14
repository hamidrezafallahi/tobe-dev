using LanguageInstitute.Domain.Entities;
using Xunit;

namespace LanguageInstitute.Tests;

public class TeacherScheduleConflictTests
{
    [Fact]
    public void P026_Same_day_partial_overlap_is_conflict()
    {
        Assert.True(TeacherScheduleConflict.Overlaps(
            DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 30),
            DayOfWeek.Monday, new TimeOnly(11, 0), new TimeOnly(12, 0)));
    }

    [Fact]
    public void P026_Adjacent_slots_are_not_conflict()
    {
        Assert.False(TeacherScheduleConflict.Overlaps(
            DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0),
            DayOfWeek.Monday, new TimeOnly(11, 0), new TimeOnly(12, 0)));
    }

    [Fact]
    public void P026_Different_days_are_not_conflict()
    {
        Assert.False(TeacherScheduleConflict.Overlaps(
            DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0),
            DayOfWeek.Tuesday, new TimeOnly(10, 0), new TimeOnly(11, 0)));
    }
}
