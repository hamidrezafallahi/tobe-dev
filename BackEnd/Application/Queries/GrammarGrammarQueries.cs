using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Grammar;

public record GetPublishedGrammarLessonsQuery(int? LanguageId = null) : IRequest<ServiceResult<List<GrammarLessonListDto>>>;

public record GetGrammarLessonBySlugQuery(string Slug) : IRequest<ServiceResult<GrammarLessonDto>>;

public record GetAllGrammarLessonsQuery(int CurrentUserId, int? LanguageId = null) : IRequest<ServiceResult<List<GrammarLessonListDto>>>;

/// <summary>Author view of one lesson (drafts included) with practice questions.</summary>
public record GetGrammarLessonForEditQuery(int Id, int CurrentUserId) : IRequest<ServiceResult<GrammarLessonDto>>;

