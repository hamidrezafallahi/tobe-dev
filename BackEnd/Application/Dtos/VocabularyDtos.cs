namespace LanguageInstitute.Application.Dtos;

public record VocabularyWordDto(int Id, string Word, string Meaning, string? Ipa, string? Example, string? Level);

/// <summary>How many words match the search at each level; <see cref="Level"/> is null for words without a level.</summary>
public record VocabularyLevelCountDto(string? Level, int Count);

/// <summary>One page of the public word list plus per-level counts for the same search (ignoring the level filter).</summary>
public record VocabularyListDto(
    IReadOnlyList<VocabularyWordDto> Records,
    int TotalCount,
    int PageNumber,
    int PageSize,
    IReadOnlyList<VocabularyLevelCountDto> LevelCounts);
