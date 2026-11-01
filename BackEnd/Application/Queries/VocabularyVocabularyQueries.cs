using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Vocabulary;

/// <summary>
/// Public word list. <paramref name="Q"/> matches the English word or the Persian meaning; exact and prefix matches
/// on the word come first. <paramref name="Level"/> is a CEFR code, or "none" for words without a level; unknown values are ignored.
/// </summary>
public record GetVocabularyWordsQuery(string? Q, string? Level, int? Page, int? PageSize)
    : IRequest<ServiceResult<VocabularyListDto>>;
