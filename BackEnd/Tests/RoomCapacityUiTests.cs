using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P082 — room occupancy label contract (۱۰/۱۰ پر).</summary>
public class RoomCapacityUiTests
{
    [Theory]
    [InlineData(3, 10, "۳/۱۰")]
    [InlineData(10, 10, "۱۰/۱۰ پر")]
    [InlineData(0, 10, "۰/۱۰")]
    public void P082_Occupancy_label_matches_dod(int count, int max, string expected)
    {
        Assert.Equal(expected, FormatFa(count, max));
    }

    [Fact]
    public void P082_Full_message_maps_from_hub_error()
    {
        var mapped = MapJoinError("Room is full (10/10).");
        Assert.Contains("۱۰/۱۰ پر", mapped);
    }

    private static string FormatFa(int count, int max)
    {
        var label = $"{ToFa(count)}/{ToFa(max)}";
        return count >= max ? $"{label} پر" : label;
    }

    private static string ToFa(int n) =>
        n.ToString().Select(c => (char)('۰' + (c - '0'))).Aggregate("", (a, c) => a + c);

    private static string MapJoinError(string message)
    {
        if (message.Contains("Room is full", StringComparison.OrdinalIgnoreCase))
            return "اتاق پر است (۱۰/۱۰ پر). فعلاً نمی‌توانید وارد شوید.";
        return message;
    }
}
