using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Public word list (the /vocabulary page). Rows come from the vocabulary seed file; a word is unique by
/// <see cref="NormalizedWord"/>. <see cref="Level"/> is the CEFR level where the word is most often met and is optional.
/// Words a teacher adds (in the panel or while pinning in class) are drafts until staff publish them; only published
/// words are on the public page, but every teacher can find and pin any word.
/// </summary>
public class VocabularyWord : BaseEntity
{
    public const int WordMaxLength = 80;
    public const int MeaningMaxLength = 300;
    public const int IpaMaxLength = 80;
    public const int ExampleMaxLength = 400;
    public const int PartOfSpeechMaxLength = 30;

    private VocabularyWord() { }

    public string Word { get; private set; } = string.Empty;
    /// <summary>Lower-cased word used for uniqueness and search.</summary>
    public string NormalizedWord { get; private set; } = string.Empty;
    public string Meaning { get; private set; } = string.Empty;
    public string? Ipa { get; private set; }
    public string? Example { get; private set; }
    /// <summary>CEFR code (A1…C2) or null when the level is unknown.</summary>
    public string? Level { get; private set; }
    /// <summary>noun, verb, phrasal verb…; optional.</summary>
    public string? PartOfSpeech { get; private set; }
    public int LanguageId { get; private set; } = ContentLanguage.EnglishId;
    public bool IsPublished { get; private set; }

    public static VocabularyWord Create(
        string word,
        string meaning,
        string? ipa,
        string? example,
        string? level,
        int? currentUserId = null,
        string? partOfSpeech = null,
        bool isPublished = true,
        int languageId = ContentLanguage.EnglishId)
    {
        var entity = new VocabularyWord { IsPublished = isPublished, LanguageId = languageId };
        entity.Set(word, meaning, ipa, example, level, partOfSpeech);
        entity.MarkCreated(currentUserId);
        return entity;
    }

    public void Update(
        string word,
        string meaning,
        string? ipa,
        string? example,
        string? level,
        int? currentUserId = null,
        string? partOfSpeech = null,
        int? languageId = null)
    {
        Set(word, meaning, ipa, example, level, partOfSpeech);
        LanguageId = languageId ?? LanguageId;
        MarkUpdated(currentUserId);
    }

    public void SetPublished(bool isPublished, int? currentUserId = null)
    {
        IsPublished = isPublished;
        MarkUpdated(currentUserId);
    }

    public static string Normalize(string word) => word.Trim().ToLowerInvariant();

    private void Set(string word, string meaning, string? ipa, string? example, string? level, string? partOfSpeech)
    {
        var cleanWord = WordText.Required(word, WordMaxLength, "Word");
        var cleanMeaning = WordText.Required(meaning, MeaningMaxLength, "Meaning");
        var cleanIpa = WordText.Optional(ipa, IpaMaxLength, "IPA");
        var cleanExample = WordText.Optional(example, ExampleMaxLength, "Example");
        var cleanLevel = string.IsNullOrWhiteSpace(level) ? null : CefrLevels.Normalize(level);
        var cleanPartOfSpeech = WordText.Optional(partOfSpeech, PartOfSpeechMaxLength, "Part of speech");

        Word = cleanWord;
        NormalizedWord = Normalize(cleanWord);
        Meaning = cleanMeaning;
        Ipa = cleanIpa;
        Example = cleanExample;
        Level = cleanLevel;
        PartOfSpeech = cleanPartOfSpeech;
    }
}
