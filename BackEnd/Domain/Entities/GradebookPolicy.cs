namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.6 default gradebook weights. Stored overrides live on GradebookWeightPolicy (P043).</summary>
public static class GradebookPolicy
{
    public const int AttendancePercent = 20;
    public const int HomeworkPercent = 40;
    public const int QuizzesPercent = 40;

    public static int ItemPercent(int score, int maxScore)
    {
        if (maxScore <= 0)
            return 0;
        var clamped = Math.Clamp(score, 0, maxScore);
        return (int)Math.Round(clamped * 100.0 / maxScore, MidpointRounding.AwayFromZero);
    }

    public static int? AveragePercent(IReadOnlyList<int> percents)
    {
        if (percents.Count == 0)
            return null;
        return (int)Math.Round(percents.Average(), MidpointRounding.AwayFromZero);
    }

    public static int Combine(
        int? attendancePercent,
        int? homeworkPercent,
        int? quizPercent,
        int attendanceWeight = AttendancePercent,
        int homeworkWeight = HomeworkPercent,
        int quizWeight = QuizzesPercent)
    {
        var total = (attendancePercent ?? 0) * attendanceWeight / 100.0
            + (homeworkPercent ?? 0) * homeworkWeight / 100.0
            + (quizPercent ?? 0) * quizWeight / 100.0;
        return (int)Math.Round(total, MidpointRounding.AwayFromZero);
    }
}
