using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Grammar;

public record CreateGrammarLessonCommand(
    string Title,
    string Slug,
    string Summary,
    string Level,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    bool IsPublished,
    int? CurrentUserId,
    int? RelatedCourseId = null,
    IReadOnlyList<GrammarPracticeInput>? Practice = null,
    int? LanguageId = null,
    int? RelatedProgramId = null) : IRequest<ServiceResult<GrammarLessonDto>>;

public record UpdateGrammarLessonCommand(
    int Id,
    string Title,
    string Slug,
    string Summary,
    string Level,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    bool IsPublished,
    int? CurrentUserId,
    int? RelatedCourseId = null,
    IReadOnlyList<GrammarPracticeInput>? Practice = null,
    int? LanguageId = null,
    int? RelatedProgramId = null) : IRequest<ServiceResult<GrammarLessonDto>>;

public record DeleteGrammarLessonCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

public record PublishGrammarLessonCommand(int Id, int CurrentUserId)
    : IRequest<ServiceResult<GrammarLessonDto>>;

