using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Classroom;

public class PinSessionGrammarCommandHandler(IUnitOfWork db)
    : IRequestHandler<PinSessionGrammarCommand, ServiceResult<PinnedGrammarResultDto>>
{
    public async Task<ServiceResult<PinnedGrammarResultDto>> Handle(PinSessionGrammarCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<PinnedGrammarResultDto>.NotFound("Session not found.");
        if (session.Status != LiveSessionStatus.Open)
            return ServiceResult<PinnedGrammarResultDto>.Conflict("Session is closed.");
        if (!ClassroomAccess.IsSessionTeacher(session, request.CurrentUserId))
            return ServiceResult<PinnedGrammarResultDto>.Forbidden("Only the teacher can pin grammar.");

        var lesson = await db.GrammarLessons.FirstOrDefaultAsync(l => l.Id == request.GrammarLessonId, cancellationToken);
        if (lesson is null)
            return ServiceResult<PinnedGrammarResultDto>.NotFound("Lesson not found.");
        // Same reach as the grammar panel: published lessons and the teacher's own drafts (staff: every draft).
        if (!lesson.IsPublished && lesson.CreatedBy != request.CurrentUserId)
        {
            var role = await db.Users.AsNoTracking()
                .Where(u => u.Id == request.CurrentUserId)
                .Select(u => u.Role.Name)
                .FirstOrDefaultAsync(cancellationToken);
            if (!RoleNames.HasStaffAccess(role))
                return ServiceResult<PinnedGrammarResultDto>.Forbidden("This lesson is another teacher's draft.");
        }
        if (await db.SessionGrammarItems.AnyAsync(
                g => g.LiveSessionId == session.Id && g.GrammarLessonId == lesson.Id, cancellationToken))
            return ServiceResult<PinnedGrammarResultDto>.Conflict("This lesson is already pinned in this session.");

        var item = SessionGrammarItem.Create(session.Id, session.ClassId, lesson.Id, request.CurrentUserId);
        db.SessionGrammarItems.Add(item);

        // Every admitted student in the room gets the lesson in "My grammar" straight away.
        var studentIds = await ClassroomAccess.PresentStudentIdsAsync(db, session, cancellationToken);
        foreach (var studentId in studentIds)
            await GrammarBank.AddAsync(db, studentId, lesson.Id, session.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<PinnedGrammarResultDto>.Ok(new PinnedGrammarResultDto(
            ClassroomMaps.Grammar(item, false), studentIds));
    }
}

public class UnpinSessionGrammarCommandHandler(IUnitOfWork db)
    : IRequestHandler<UnpinSessionGrammarCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(UnpinSessionGrammarCommand request, CancellationToken cancellationToken)
    {
        var item = await db.SessionGrammarItems
            .Include(g => g.LiveSession).ThenInclude(s => s.Class)
            .FirstOrDefaultAsync(g => g.Id == request.GrammarItemId && g.LiveSessionId == request.SessionId,
                cancellationToken);
        if (item is null)
            return ServiceResult<object>.NotFound("Lesson not found.");
        if (!ClassroomAccess.IsSessionTeacher(item.LiveSession, request.CurrentUserId))
            return ServiceResult<object>.Forbidden("Only the teacher can unpin grammar.");

        item.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { id = item.Id, removed = true });
    }
}

public class SaveSessionGrammarCommandHandler(IUnitOfWork db)
    : IRequestHandler<SaveSessionGrammarCommand, ServiceResult<GrammarSaveResultDto>>
{
    public async Task<ServiceResult<GrammarSaveResultDto>> Handle(SaveSessionGrammarCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<GrammarSaveResultDto>.NotFound("Session not found.");
        if (await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken) is null)
            return ServiceResult<GrammarSaveResultDto>.Forbidden("You are not part of this class.");

        var query = db.SessionGrammarItems.Where(g => g.LiveSessionId == session.Id);
        if (request.GrammarItemId is int itemId)
            query = query.Where(g => g.Id == itemId);
        var lessonIds = await query.Select(g => g.GrammarLessonId).Distinct().ToListAsync(cancellationToken);
        if (request.GrammarItemId is not null && lessonIds.Count == 0)
            return ServiceResult<GrammarSaveResultDto>.NotFound("Lesson not found.");

        var added = 0;
        foreach (var lessonId in lessonIds)
        {
            if (await GrammarBank.AddAsync(db, request.CurrentUserId, lessonId, session.Id, cancellationToken))
                added++;
        }
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<GrammarSaveResultDto>.Ok(new GrammarSaveResultDto(added, lessonIds.Count - added));
    }
}

public class DeleteStudentGrammarCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteStudentGrammarCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteStudentGrammarCommand request, CancellationToken cancellationToken)
    {
        var item = await db.StudentGrammarLessons.FirstOrDefaultAsync(
            g => g.Id == request.Id && g.UserId == request.CurrentUserId, cancellationToken);
        if (item is null)
            return ServiceResult<object>.NotFound("Lesson not found.");
        item.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}
