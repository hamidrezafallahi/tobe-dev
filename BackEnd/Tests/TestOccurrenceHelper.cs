namespace LanguageInstitute.Tests;

internal static class TestOccurrenceHelper
{
    private static int _slot;

    public static (int DayOfWeek, string StartTime, string EndTime) NextScheduleSlot()
    {
        var n = Interlocked.Increment(ref _slot);
        var hour = 8 + (n % 10);
        var dayOffset = n / 10;
        var day = DateTime.UtcNow.AddDays(dayOffset).DayOfWeek;
        return ((int)day, $"{hour:D2}:00:00", $"{hour + 1:D2}:00:00");
    }
}
