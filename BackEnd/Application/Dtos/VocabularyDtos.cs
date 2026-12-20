namespace LanguageInstitute.Application.Dtos;

/// <summary>
/// One word of the list. <see cref="IsPublished"/> is false for a teacher's draft (not on the public page);
/// <see cref="CanEdit"/> says whether the caller may change it (staff: any word, a teacher: their own drafts).
/// </summary>
public record VocabularyWordDto(
    int Id,
    string Word,
    string Meaning,
    string? Ipa,
    string? Example,
    string? Level,
    string? PartOfSpeech = null,
    bool IsPublished = true,
    bool CanEdit = false,
    int LanguageId = 1);

/// <summary>How many words match the search at each level; <see cref="Level"/> is null for words without a level.</summary>
public record VocabularyLevelCountDto(string? Level, int Count);

/// <summary>One page of the public word list plus per-level counts for the same search (ignoring the level filter).</summary>
public record VocabularyListDto(
    IReadOnlyList<VocabularyWordDto> Records,
    int TotalCount,
    int PageNumber,
    int PageSize,
    IReadOnlyList<VocabularyLevelCountDto> LevelCounts,
    DateTime? LastModified = null);
