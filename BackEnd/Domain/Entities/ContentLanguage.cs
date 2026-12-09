using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public sealed class ContentLanguage
{
    public const int EnglishId = 1;
    public const int NameMaxLength = 80;

    private ContentLanguage() { }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;

    public static ContentLanguage Create(string? name)
    {
        var cleaned = WordText.Required(name ?? string.Empty, NameMaxLength, "Language name");
        cleaned = string.Join(" ", cleaned.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Normalize();
        if (cleaned.Length > NameMaxLength || !cleaned.Any(char.IsLetter) || cleaned.Any(char.IsControl))
            throw new DomainException("Enter a valid language name.");
        return new ContentLanguage { Name = cleaned, NormalizedName = cleaned.ToUpperInvariant() };
    }
}
