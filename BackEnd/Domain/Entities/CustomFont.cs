using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// A font the admin uploaded for the site theme. The file lives under uploads/fonts/{id}; a theme refers to it by
/// the key "custom-{Id}" (<see cref="KeyFor"/>).
/// </summary>
public class CustomFont : BaseEntity
{
    public const string KeyPrefix = "custom-";
    public const int MaxNameLength = 60;
    public const int FileUrlMaxLength = 300;

    public static readonly IReadOnlyCollection<string> Categories = new[] { "general", "formal", "fancy" };

    private CustomFont() { }

    public string NameFa { get; private set; } = string.Empty;
    public string NameEn { get; private set; } = string.Empty;
    /// <summary>general / formal / fancy (the same three groups as the bundled fonts).</summary>
    public string Category { get; private set; } = "general";
    public string FileUrl { get; private set; } = string.Empty;

    public string Key => KeyFor(Id);

    public static string KeyFor(int id) => $"{KeyPrefix}{id}";

    /// <summary>The id inside a "custom-{id}" key; null for any other key.</summary>
    public static int? IdFromKey(string? key)
    {
        if (key is null || !key.StartsWith(KeyPrefix, StringComparison.Ordinal))
            return null;
        return int.TryParse(key.AsSpan(KeyPrefix.Length), out var id) && id > 0 ? id : null;
    }

    public static CustomFont Create(string? nameFa, string? nameEn, string? category, int? currentUserId)
    {
        var font = new CustomFont();
        font.Apply(nameFa, nameEn, category);
        font.MarkCreated(currentUserId);
        return font;
    }

    public void Update(string? nameFa, string? nameEn, string? category, int currentUserId)
    {
        Apply(
            string.IsNullOrWhiteSpace(nameFa) ? NameFa : nameFa,
            string.IsNullOrWhiteSpace(nameEn) ? NameEn : nameEn,
            string.IsNullOrWhiteSpace(category) ? Category : category);
        MarkUpdated(currentUserId);
    }

    public void SetFile(string fileUrl, int currentUserId)
    {
        if (string.IsNullOrWhiteSpace(fileUrl))
            throw new DomainException("The font file is required.");
        FileUrl = fileUrl;
        MarkUpdated(currentUserId);
    }

    private void Apply(string? nameFa, string? nameEn, string? category)
    {
        var fa = nameFa?.Trim() ?? string.Empty;
        var en = nameEn?.Trim() ?? string.Empty;
        if (fa.Length == 0 && en.Length == 0)
            throw new DomainException("The font name is required.");
        if (fa.Length > MaxNameLength || en.Length > MaxNameLength)
            throw new DomainException($"The font name can be at most {MaxNameLength} characters.");

        var cat = string.IsNullOrWhiteSpace(category) ? "general" : category.Trim().ToLowerInvariant();
        if (!Categories.Contains(cat))
            throw new DomainException("The font category must be general, formal or fancy.");

        NameFa = fa.Length > 0 ? fa : en;
        NameEn = en.Length > 0 ? en : fa;
        Category = cat;
    }
}
