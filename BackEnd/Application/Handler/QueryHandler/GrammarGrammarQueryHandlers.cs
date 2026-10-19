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
        var lessons = await db.GrammarLessons
            .AsNoTracking()
            .Include(l => l.PracticeQuestions)
            .Where(l => l.IsPublished)
            .ToListAsync(cancellationToken);

        var items = GrammarOrdering.Sort(lessons).Select(GrammarMap.ToListDto).ToList();
        return ServiceResult<List<GrammarLessonListDto>>.Ok(items);
    }
}

public class GetGrammarLessonBySlugQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetGrammarLessonBySlugQuery, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(GetGrammarLessonBySlugQuery request, CancellationToken cancellationToken)
    {
        var lesson = await db.GrammarLessons
            .AsNoTracking()
            .Include(l => l.PracticeQuestions)
            .Include(l => l.RelatedCourse)
            .FirstOrDefaultAsync(l => l.Slug == request.Slug && l.IsPublished, cancellationToken);
        if (lesson is null)
            return ServiceResult<GrammarLessonDto>.Failed("Lesson not found.");

        // Previous / next lesson in the same order as the public list (by CEFR level, then title).
        var all = await db.GrammarLessons.AsNoTracking()
            .Where(l => l.IsPublished)
            .ToListAsync(cancellationToken);
        var ordered = GrammarOrdering.Sort(all).ToList();
        var index = ordered.FindIndex(l => l.Id == lesson.Id);
        var previous = index > 0 ? ordered[index - 1] : null;
        var next = index >= 0 && index < ordered.Count - 1 ? ordered[index + 1] : null;

        return ServiceResult<GrammarLessonDto>.Ok(Map(lesson) with
        {
            Previous = previous is null ? null : new GrammarNeighborDto(previous.Slug, previous.Title, previous.Level),
            Next = next is null ? null : new GrammarNeighborDto(next.Slug, next.Title, next.Level)
        });
    }

    internal static GrammarLessonDto Map(GrammarLesson lesson) => new(
        lesson.Id, lesson.Title, lesson.Slug, lesson.Summary, lesson.ContentHtml,
        lesson.ContentMd, lesson.PdfPath, lesson.Level, lesson.IsPublished,
        lesson.ReadMinutes(),
        lesson.RelatedCourseId,
        lesson.RelatedCourse?.Name,
        lesson.RelatedCourse?.LevelCode,
        GrammarMap.Practice(lesson));
}

internal static class GrammarOrdering
{
    public static IEnumerable<GrammarLesson> Sort(IEnumerable<GrammarLesson> lessons) =>
        lessons
            .OrderBy(l => LevelRank(l.Level))
            .ThenBy(l => l.Title, StringComparer.OrdinalIgnoreCase);

    private static int LevelRank(string level)
    {
        var index = LanguageInstitute.Domain.Enums.CefrLevels.Codes.ToList().IndexOf(level);
        return index < 0 ? int.MaxValue : index;
    }
}

internal static class GrammarMap
{
    public static GrammarLessonListDto ToListDto(GrammarLesson l) => new(
        l.Id, l.Title, l.Slug, l.Summary, l.Level, l.IsPublished, l.ContentMd,
        l.ReadMinutes(),
        !string.IsNullOrWhiteSpace(l.PdfPath),
        l.PracticeQuestions.Count(q => !q.IsDeleted));

    public static List<GrammarPracticeDto> Practice(GrammarLesson lesson) =>
        lesson.PracticeQuestions
            .Where(q => !q.IsDeleted)
            .OrderBy(q => q.SortOrder)
            .Select(q => new GrammarPracticeDto(q.Id, q.SortOrder, q.Prompt, q.OptionList.ToList(), q.CorrectIndex, q.Explanation))
            .ToList();
}

public class GetGrammarLessonForEditQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetGrammarLessonForEditQuery, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(GetGrammarLessonForEditQuery request, CancellationToken cancellationToken)
    {
        var access = await GrammarAuth.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<GrammarLessonDto>.Failed(access.Error.Error!, access.Error.StatusCode);

        var lesson = await db.GrammarLessons
            .AsNoTracking()
            .Include(l => l.PracticeQuestions)
            .Include(l => l.RelatedCourse)
            .FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);
        if (lesson is null)
            return ServiceResult<GrammarLessonDto>.NotFound("Lesson not found.");
        if (access.IsTeacher && !lesson.IsPublished && lesson.CreatedBy != request.CurrentUserId)
            return ServiceResult<GrammarLessonDto>.Forbidden("Teachers can only open their own drafts.");

        return ServiceResult<GrammarLessonDto>.Ok(GetGrammarLessonBySlugQueryHandler.Map(lesson));
    }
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

        var lessons = await query
            .AsNoTracking()
            .Include(l => l.PracticeQuestions)
            .ToListAsync(cancellationToken);
        var items = lessons
            .OrderBy(l => l.IsPublished)
            .ThenBy(l => l.Level)
            .ThenBy(l => l.Title)
            .Select(GrammarMap.ToListDto)
            .ToList();

        return ServiceResult<List<GrammarLessonListDto>>.Ok(items);
    }
}


