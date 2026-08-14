using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.6 — three fixed Writing criteria (P045). Speaking/custom rubrics stay out.</summary>
public static class WritingRubric
{
    public const string Content = "Content";
    public const string Organization = "Organization";
    public const string Language = "Language";

    public static int Combine(int content, int organization, int language)
    {
        return (int)Math.Round(
            (content + organization + language) / 3.0,
            MidpointRounding.AwayFromZero);
    }

    public static void EnsureValid(int content, int organization, int language, int maxScore)
    {
        if (maxScore <= 0)
            throw new DomainException("Max score must be positive.");
        EnsureOne(content, maxScore, Content);
        EnsureOne(organization, maxScore, Organization);
        EnsureOne(language, maxScore, Language);
    }

    private static void EnsureOne(int value, int maxScore, string criterion)
    {
        if (value < 0 || value > maxScore)
            throw new DomainException($"{criterion} must be between 0 and max score.");
    }
}
