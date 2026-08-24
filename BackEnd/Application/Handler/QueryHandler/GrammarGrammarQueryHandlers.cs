using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Grammar;

public class GetPublishedGrammarLessonsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublishedGrammarLessonsQuery, ServiceResult<List<GrammarLessonListDto>>>
{
    public async Task<ServiceResult<List<GrammarLessonListDto>>> Handle(GetPublishedGrammarLessonsQuery request, CancellationToken cancellationToken)
    {
        var items = await db.GrammarLessons
            .Where(l => l.IsPublished)
            .OrderBy(l => l.Level).ThenBy(l => l.Title)
            .Select(l => new GrammarLessonListDto(l.Id, l.Title, l.Slug, l.Summary, l.Level, l.IsPublished, l.ContentMd))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<GrammarLessonListDto>>.Ok(items);
    }
}

public class GetGrammarLessonBySlugQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetGrammarLessonBySlugQuery, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(GetGrammarLessonBySlugQuery request, CancellationToken cancellationToken)
    {
        var lesson = await db.GrammarLessons
            .FirstOrDefaultAsync(l => l.Slug == request.Slug && l.IsPublished, cancellationToken);
        if (lesson is null)
            return ServiceResult<GrammarLessonDto>.Failed("Lesson not found.");

        return ServiceResult<GrammarLessonDto>.Ok(Map(lesson));
    }

    internal static GrammarLessonDto Map(GrammarLesson lesson) => new(
        lesson.Id, lesson.Title, lesson.Slug, lesson.Summary, lesson.ContentHtml,
        lesson.ContentMd, lesson.PdfPath, lesson.Level, lesson.IsPublished);
}

public class GetAllGrammarLessonsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetAllGrammarLessonsQuery, ServiceResult<List<GrammarLessonListDto>>>
{
    public async Task<ServiceResult<List<GrammarLessonListDto>>> Handle(GetAllGrammarLessonsQuery request, CancellationToken cancellationToken)
    {
        var access = await GrammarAuth.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<List<GrammarLessonListDto>>.Failed(access.Error.Error!, access.Error.StatusCode);

        var query = db.GrammarLessons.AsQueryable();
        if (access.IsTeacher)
            query = query.Where(l => l.IsPublished || l.CreatedBy == request.CurrentUserId);

        var items = await query
            .OrderBy(l => l.IsPublished).ThenBy(l => l.Level).ThenBy(l => l.Title)
            .Select(l => new GrammarLessonListDto(l.Id, l.Title, l.Slug, l.Summary, l.Level, l.IsPublished, l.ContentMd))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<GrammarLessonListDto>>.Ok(items);
    }
}


