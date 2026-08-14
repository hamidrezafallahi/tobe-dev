using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Xunit;

namespace LanguageInstitute.Tests;

public class LiveAttendancePolicyTests
{
    [Fact]
    public void P024_Never_joined_is_Absent()
    {
        Assert.Equal(AttendanceStatus.Absent, LiveAttendancePolicy.Suggest(0, 3600, everJoined: false));
    }

    [Fact]
    public void P024_Below_threshold_is_Late()
    {
        var threshold = LiveAttendancePolicy.PresentThresholdSeconds(120);
        Assert.True(threshold >= 30);
        Assert.Equal(AttendanceStatus.Late, LiveAttendancePolicy.Suggest(threshold - 1, 120, everJoined: true));
    }

    [Fact]
    public void P024_At_or_above_threshold_is_Present()
    {
        var duration = 120;
        var threshold = LiveAttendancePolicy.PresentThresholdSeconds(duration);
        Assert.Equal(AttendanceStatus.Present, LiveAttendancePolicy.Suggest(threshold, duration, everJoined: true));
        Assert.Equal(AttendanceStatus.Present, LiveAttendancePolicy.Suggest(threshold + 10, duration, everJoined: true));
    }

    [Fact]
    public void P024_PresentSeconds_uses_left_or_session_end()
    {
        var joined = new DateTime(2026, 8, 14, 10, 0, 0, DateTimeKind.Utc);
        var left = joined.AddMinutes(2);
        Assert.Equal(120, LiveAttendancePolicy.PresentSeconds(joined, left, joined.AddHours(1)));
        Assert.Equal(180, LiveAttendancePolicy.PresentSeconds(joined, null, joined.AddMinutes(3)));
    }
}
