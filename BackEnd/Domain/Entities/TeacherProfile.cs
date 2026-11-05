using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>Public site — marketing profile of a Teacher user (one per user). Shown only when published.</summary>
public class TeacherProfile : BaseEntity
{
    public const int HeadlineMaxLength = 200;
    public const int BioMaxLength = 4000;
    public const int PhotoUrlMaxLength = 500;
    public const int TeachingStyleMaxLength = 2000;
    public const int IntroVideoUrlMaxLength = 500;

    private TeacherProfile() { }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string? Headline { get; private set; }
    public string? Bio { get; private set; }
    public string? TeachingStyle { get; private set; }
    public string? PhotoUrl { get; private set; }
    public int? YearsOfExperience { get; private set; }
    public TeachingModes TeachingModes { get; private set; }
    public bool IsPublished { get; private set; }
    public int SortOrder { get; private set; }
    /// <summary>Optional one-minute intro video (absolute URL or /uploads path).</summary>
    public string? IntroVideoUrl { get; private set; }

    public ICollection<TeacherProfileLanguage> Languages { get; private set; } = new List<TeacherProfileLanguage>();

    public static TeacherProfile Create(
        int userId,
        string? headline,
        string? bio,
        string? teachingStyle,
        string? photoUrl,
        int? yearsOfExperience,
        TeachingModes teachingModes,
        bool isPublished,
        int sortOrder = 0,
        int? currentUserId = null)
    {
        if (userId <= 0)
            throw new DomainException("Teacher is required.");

        var profile = new TeacherProfile { UserId = userId };
        profile.Apply(headline, bio, teachingStyle, photoUrl, yearsOfExperience, teachingModes, isPublished, sortOrder);
        profile.MarkCreated(currentUserId);
        return profile;
    }

    public void Update(
        string? headline,
        string? bio,
        string? teachingStyle,
        string? photoUrl,
        int? yearsOfExperience,
        TeachingModes teachingModes,
        bool isPublished,
        int sortOrder,
        int? currentUserId = null)
    {
        Apply(headline, bio, teachingStyle, photoUrl, yearsOfExperience, teachingModes, isPublished, sortOrder);
        MarkUpdated(currentUserId);
    }

    public void SetIntroVideo(string? url, int? currentUserId = null)
    {
        IntroVideoUrl = PublicUrl.Normalize(url, IntroVideoUrlMaxLength);
        MarkUpdated(currentUserId);
    }

    /// <summary>Replaces the language/level list. Duplicate languages are merged.</summary>
    public void ReplaceLanguages(IEnumerable<(string Language, IEnumerable<string> Levels)> languages, int? currentUserId = null)
    {
        var merged = new Dictionary<string, (string Name, HashSet<string> Levels)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (language, levels) in languages)
        {
            var name = TeacherProfileLanguage.NormalizeLanguage(language);
            if (!merged.TryGetValue(name, out var entry))
            {
                entry = (name, new HashSet<string>(StringComparer.Ordinal));
                merged[name] = entry;
            }
            foreach (var level in levels ?? [])
                entry.Levels.Add(CefrLevels.Normalize(level));
        }

        if (merged.Count > 10)
            throw new DomainException("A teacher can list at most 10 languages.");

        Languages.Clear();
        var order = 0;
        foreach (var (name, levels) in merged.Values)
            Languages.Add(TeacherProfileLanguage.Create(Id, name, levels, order++, currentUserId));
        MarkUpdated(currentUserId);
    }

    private void Apply(
        string? headline,
        string? bio,
        string? teachingStyle,
        string? photoUrl,
        int? yearsOfExperience,
        TeachingModes teachingModes,
        bool isPublished,
        int sortOrder)
    {
        if (yearsOfExperience is < 0 or > 70)
            throw new DomainException("Years of experience must be between 0 and 70.");
        if ((int)teachingModes < 0 || (int)teachingModes > (int)(TeachingModes.Online | TeachingModes.Private | TeachingModes.SemiPrivate | TeachingModes.Group | TeachingModes.InPerson))
            throw new DomainException("Teaching modes are invalid.");

        Headline = Limit(headline, HeadlineMaxLength, "Headline");
        Bio = Limit(bio, BioMaxLength, "Bio");
        TeachingStyle = Limit(teachingStyle, TeachingStyleMaxLength, "Teaching style");
        PhotoUrl = PublicUrl.Normalize(photoUrl, PhotoUrlMaxLength);
        YearsOfExperience = yearsOfExperience;
        TeachingModes = teachingModes;
        IsPublished = isPublished;
        SortOrder = sortOrder;
    }

    internal static string? Limit(string? value, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"{field} must be at most {max} characters.");
        return trimmed;
    }
}

/// <summary>One language a teacher teaches, with the CEFR levels they cover.</summary>
public class TeacherProfileLanguage : BaseEntity
{
    public const int LanguageMaxLength = 60;

    private TeacherProfileLanguage() { }

    public int TeacherProfileId { get; private set; }
    public TeacherProfile TeacherProfile { get; private set; } = null!;
    public string Language { get; private set; } = string.Empty;
    /// <summary>Comma-separated CEFR codes in canonical order, e.g. "A1,A2,B1".</summary>
    public string Levels { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }

    public IReadOnlyList<string> LevelList =>
        string.IsNullOrEmpty(Levels) ? [] : Levels.Split(',', StringSplitOptions.RemoveEmptyEntries);

    internal static TeacherProfileLanguage Create(
        int teacherProfileId,
        string language,
        IEnumerable<string> levels,
        int sortOrder,
        int? currentUserId)
    {
        var entity = new TeacherProfileLanguage
        {
            TeacherProfileId = teacherProfileId,
            Language = NormalizeLanguage(language),
            Levels = string.Join(',', CefrLevels.Codes.Where(c => levels.Contains(c))),
            SortOrder = sortOrder
        };
        entity.MarkCreated(currentUserId);
        return entity;
    }

    internal static string NormalizeLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            throw new DomainException("Language is required.");
        var trimmed = language.Trim();
        if (trimmed.Length > LanguageMaxLength)
            throw new DomainException($"Language must be at most {LanguageMaxLength} characters.");
        return trimmed;
    }
}

/// <summary>Validation for image links shown on public pages (http/https or site-relative only).</summary>
public static class PublicUrl
{
    public static string? Normalize(string? url, int max)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;
        var trimmed = url.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"URL must be at most {max} characters.");
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal))
            return trimmed;
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            return trimmed;
        throw new DomainException("URL must be an http(s) link or a site path starting with '/'.");
    }
}
