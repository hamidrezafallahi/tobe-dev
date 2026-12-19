using LanguageInstitute.Application.Common.Interfaces;

namespace LanguageInstitute.Application.Common.IndexNow;

public static class IndexNowPaths
{
    public const string Home = "/";
    public const string Courses = "/courses";
    public const string Schedule = "/schedule";
    public const string Articles = "/articles";
    public const string Grammar = "/grammar";
    public const string Vocabulary = "/vocabulary";
    public const string Teachers = "/teachers";
    public const string Faq = "/faq";
    public const string Library = "/library";
    public const string About = "/about";
    public const string Contact = "/contact";

    public static string Course(int id) => id > 0 ? $"/courses/{id}" : string.Empty;
    public static string Article(string? slug) => Join("articles", slug);
    public static string GrammarLesson(string? slug) => Join("grammar", slug);
    public static string Teacher(int id) => id > 0 ? $"/teachers/{id}" : string.Empty;

    public static async Task NotifyAsync(
        IIndexNowNotifier? notifier,
        CancellationToken cancellationToken,
        params string?[] paths)
    {
        if (notifier is null)
            return;

        var unique = paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (unique.Length == 0)
            return;

        try
        {
            await notifier.NotifyAsync(unique, cancellationToken);
        }
        catch
        {
            // Publication must succeed even if IndexNow dispatch fails.
        }
    }

    private static string Join(string prefix, string? slug)
    {
        var value = slug?.Trim().Trim('/');
        return string.IsNullOrWhiteSpace(value) ? string.Empty : $"/{prefix}/{value}";
    }
}
