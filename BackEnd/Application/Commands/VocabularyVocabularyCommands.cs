using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Vocabulary;

/// <summary>
/// Adds a word. <paramref name="Level"/> is an optional CEFR code. Staff choose whether it is published (default yes);
/// a teacher's word is always a draft until staff publish it.
/// </summary>
public record CreateVocabularyWordCommand(
    string Word,
    string Meaning,
    string? Ipa,
    string? Example,
    string? Level,
    int CurrentUserId,
    string? PartOfSpeech = null,
    bool? IsPublished = null,
    int? LanguageId = null) : IRequest<ServiceResult<VocabularyWordDto>>;

/// <summary>
/// Replaces every field of a word; empty optional fields are cleared. Staff edit any word and may publish or unpublish it
/// (<paramref name="IsPublished"/> null keeps it as it is); a teacher edits only their own drafts.
/// </summary>
public record UpdateVocabularyWordCommand(
    int Id,
    string Word,
    string Meaning,
    string? Ipa,
    string? Example,
    string? Level,
    int CurrentUserId,
    string? PartOfSpeech = null,
    bool? IsPublished = null,
    int? LanguageId = null) : IRequest<ServiceResult<VocabularyWordDto>>;

public record DeleteVocabularyWordCommand(int Id, int CurrentUserId) : IRequest<ServiceResult<object>>;
