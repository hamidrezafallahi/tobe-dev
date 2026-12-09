using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Vocabulary;

/// <summary>
/// Public word list. <paramref name="Q"/> matches the English word or the Persian meaning; exact and prefix matches
/// on the word come first. <paramref name="Level"/> is a CEFR code, or "none" for words without a level; unknown values are ignored.
/// Without <paramref name="CurrentUserId"/> only published words are listed (public page); with it (teacher or staff panel,
/// classroom pin search) drafts are included too, and <paramref name="DraftsOnly"/> lists only drafts (for staff to review).
/// </summary>
public record GetVocabularyWordsQuery(
    string? Q,
    string? Level,
    int? Page,
    int? PageSize,
    int? CurrentUserId = null,
    bool DraftsOnly = false,
    int? LanguageId = null)
    : IRequest<ServiceResult<VocabularyListDto>>;
