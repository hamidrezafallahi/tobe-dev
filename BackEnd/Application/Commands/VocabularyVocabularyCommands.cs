using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Vocabulary;

/// <summary>Adds a word to the public list. <paramref name="Level"/> is an optional CEFR code.</summary>
public record CreateVocabularyWordCommand(
    string Word,
    string Meaning,
    string? Ipa,
    string? Example,
    string? Level,
    int CurrentUserId) : IRequest<ServiceResult<VocabularyWordDto>>;

/// <summary>Replaces every field of a word; empty optional fields are cleared.</summary>
public record UpdateVocabularyWordCommand(
    int Id,
    string Word,
    string Meaning,
    string? Ipa,
    string? Example,
    string? Level,
    int CurrentUserId) : IRequest<ServiceResult<VocabularyWordDto>>;

public record DeleteVocabularyWordCommand(int Id, int CurrentUserId) : IRequest<ServiceResult<object>>;
