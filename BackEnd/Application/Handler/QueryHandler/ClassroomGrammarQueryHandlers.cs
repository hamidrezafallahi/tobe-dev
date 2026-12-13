using Common;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Grammar;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Classroom;

public class GetSessionGrammarQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionGrammarQuery, ServiceResult<List<SessionGrammarDto>>>
{
    public async Task<ServiceResult<List<SessionGrammarDto>>> Handle(GetSessionGrammarQuery request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<List<SessionGrammarDto>>.NotFound("Session not found.");
        if (await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken) is null)
            return ServiceResult<List<SessionGrammarDto>>.Forbidden("You are not part of this class.");

        var items = await db.SessionGrammarItems.AsNoTracking()
            .Include(g => g.GrammarLesson)
            .Where(g => g.LiveSessionId == session.Id)
            .OrderBy(g => g.CreatedAt)
            .ToListAsync(cancellationToken);
        var lessonIds = items.Select(g => g.GrammarLessonId).Distinct().ToList();
        var saved = (await db.StudentGrammarLessons.AsNoTracking()
            .Where(g => g.UserId == request.CurrentUserId && lessonIds.Contains(g.GrammarLessonId))
            .Select(g => g.GrammarLessonId)
            .ToListAsync(cancellationToken)).ToHashSet();
        return ServiceResult<List<SessionGrammarDto>>.Ok(
            items.Select(g => ClassroomMaps.Grammar(g, saved.Contains(g.GrammarLessonId))).ToList());
    }
}

public class GetGrammarBankQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetGrammarBankQuery, ServiceResult<List<StudentGrammarDto>>>
{
    public async Task<ServiceResult<List<StudentGrammarDto>>> Handle(GetGrammarBankQuery request, CancellationToken cancellationToken)
    {
        var items = await db.StudentGrammarLessons.AsNoTracking()
            .Include(g => g.GrammarLesson)
            .Where(g => g.UserId == request.CurrentUserId)
            .OrderByDescending(g => g.CreatedAt)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<StudentGrammarDto>>.Ok(items.Select(ClassroomMaps.StudentGrammar).ToList());
    }
}

public class GetGrammarBankLessonQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetGrammarBankLessonQuery, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(GetGrammarBankLessonQuery request, CancellationToken cancellationToken)
    {
        var lessonId = await db.StudentGrammarLessons.AsNoTracking()
            .Where(g => g.Id == request.Id && g.UserId == request.CurrentUserId)
            .Select(g => (int?)g.GrammarLessonId)
            .FirstOrDefaultAsync(cancellationToken);
        if (lessonId is null)
            return ServiceResult<GrammarLessonDto>.NotFound("Lesson not found.");

        var query = db.GrammarLessons.AsNoTracking()
            .Include(l => l.PracticeQuestions).Include(l => l.RelatedProgram).AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(l => l.RelatedCourse);
        var lesson = await query.FirstOrDefaultAsync(l => l.Id == lessonId, cancellationToken);
        return lesson is null
            ? ServiceResult<GrammarLessonDto>.NotFound("Lesson not found.")
            : ServiceResult<GrammarLessonDto>.Ok(GetGrammarLessonBySlugQueryHandler.Map(lesson));
    }
}
