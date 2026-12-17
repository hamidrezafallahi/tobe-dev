using Common;
using LanguageInstitute.Application.Common.Authorization;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Classroom;

public class AddSessionFileCommandHandler(IUnitOfWork db)
    : IRequestHandler<AddSessionFileCommand, ServiceResult<SessionFileDto>>
{
    public async Task<ServiceResult<SessionFileDto>> Handle(AddSessionFileCommand request, CancellationToken cancellationToken)
    {
        var session = await ClassroomAccess.LoadSessionAsync(db, request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionFileDto>.NotFound("Session not found.");
        if (session.Status != LiveSessionStatus.Open)
            return ServiceResult<SessionFileDto>.Conflict("Session is closed.");
        var access = await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken);
        if (access is null)
            return ServiceResult<SessionFileDto>.Forbidden("You are not part of this class.");

        LibraryItem item;
        try
        {
            item = LibraryItem.Create(request.Title, request.MediaType, request.FilePath, request.MimeType, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<SessionFileDto>.Failed(ex.Message);
        }
        db.LibraryItems.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        db.ClassMaterials.Add(ClassMaterial.Create(session.ClassId, item.Id, request.CurrentUserId));
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<SessionFileDto>.Ok(new SessionFileDto(
            item.Id, item.Title, item.MediaType.ToString(), item.MimeType, item.UploadedByUserId, (access.User.FirstName + " " + access.User.LastName), item.CreatedAt,
            item.PlaybackStatus.ToString()));
    }
}

public class RemoveSessionFileCommandHandler(IUnitOfWork db)
    : IRequestHandler<RemoveSessionFileCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(RemoveSessionFileCommand request, CancellationToken cancellationToken)
    {
        var session = await ClassroomAccess.LoadSessionAsync(db, request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<object>.NotFound("Session not found.");
        var access = await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken);
        if (access is null || !(access.IsTeacher || RoleNames.HasDirectorAccess(access.User.Role.Name)))
            return ServiceResult<object>.Forbidden("Only the teacher can remove class files.");

        var links = await db.ClassMaterials
            .Where(m => m.ClassId == session.ClassId && m.LibraryItemId == request.LibraryItemId)
            .ToListAsync(cancellationToken);
        if (links.Count == 0)
            return ServiceResult<object>.NotFound("File not found in this class.");
        foreach (var link in links)
            link.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { removed = request.LibraryItemId });
    }
}

public class SetSessionAgendaCommandHandler(IUnitOfWork db)
    : IRequestHandler<SetSessionAgendaCommand, ServiceResult<SessionAgendaDto>>
{
    public async Task<ServiceResult<SessionAgendaDto>> Handle(SetSessionAgendaCommand request, CancellationToken cancellationToken)
    {
        var session = await ClassroomAccess.LoadSessionAsync(db, request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionAgendaDto>.NotFound("Session not found.");
        var access = await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken);
        if (access is null || !(access.IsTeacher || RoleNames.HasDirectorAccess(access.User.Role.Name)))
            return ServiceResult<SessionAgendaDto>.Forbidden("Only the teacher can change the lesson plan.");

        try
        {
            var steps = (request.Steps ?? [])
                .Select(s => (s.Title, s.Minutes))
                .ToList();
            session.SetAgenda(request.Topic, steps, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<SessionAgendaDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<SessionAgendaDto>.Ok(ClassroomMaps.Agenda(session));
    }
}

public class SetAgendaStepCommandHandler(IUnitOfWork db)
    : IRequestHandler<SetAgendaStepCommand, ServiceResult<SessionAgendaDto>>
{
    public async Task<ServiceResult<SessionAgendaDto>> Handle(SetAgendaStepCommand request, CancellationToken cancellationToken)
    {
        var session = await ClassroomAccess.LoadSessionAsync(db, request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionAgendaDto>.NotFound("Session not found.");
        if (session.TeacherUserId != request.CurrentUserId && session.Class?.TeacherUserId != request.CurrentUserId)
            return ServiceResult<SessionAgendaDto>.Forbidden("Only the teacher can move the lesson on.");

        try
        {
            session.SetAgendaStep(request.Index, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<SessionAgendaDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<SessionAgendaDto>.Ok(ClassroomMaps.Agenda(session));
    }
}

public class PinSessionWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<PinSessionWordCommand, ServiceResult<PinnedWordResultDto>>
{
    public async Task<ServiceResult<PinnedWordResultDto>> Handle(PinSessionWordCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<PinnedWordResultDto>.NotFound("Session not found.");
        if (session.Status != LiveSessionStatus.Open)
            return ServiceResult<PinnedWordResultDto>.Conflict("Session is closed.");
        if (!ClassroomAccess.IsSessionTeacher(session, request.CurrentUserId))
            return ServiceResult<PinnedWordResultDto>.Forbidden("Only the teacher can pin words.");

        var (word, ipa, partOfSpeech, meaning, example) =
            (request.Word, request.Ipa, request.PartOfSpeech, request.Meaning, request.Example);
        var languageId = request.LanguageId ?? ContentLanguage.EnglishId;
        if (request.VocabularyWordId is int vocabularyWordId)
        {
            var saved = await db.VocabularyWords.AsNoTracking()
                .FirstOrDefaultAsync(w => w.Id == vocabularyWordId, cancellationToken);
            if (saved is null)
                return ServiceResult<PinnedWordResultDto>.NotFound("Word not found.");
            languageId = saved.LanguageId;
            // The word list allows longer examples than a pinned card.
            (word, ipa, partOfSpeech, meaning, example) = (saved.Word, saved.Ipa, saved.PartOfSpeech, saved.Meaning,
                Clip(saved.Example, SessionVocabularyItem.ExampleMaxLength));
        }

        else if (request.LanguageId is not null &&
                 !await db.ContentLanguages.AnyAsync(l => l.Id == languageId, cancellationToken))
        {
            return ServiceResult<PinnedWordResultDto>.Failed("Language not found.");
        }

        SessionVocabularyItem item;
        try
        {
            item = SessionVocabularyItem.Create(
                session.Id, session.ClassId, word, ipa, partOfSpeech, meaning, example, request.CurrentUserId, languageId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PinnedWordResultDto>.Failed(ex.Message);
        }

        db.SessionVocabularyItems.Add(item);
        await db.SaveChangesAsync(cancellationToken);

        // Every admitted student in the room gets the word in their bank straight away.
        var studentIds = await ClassroomAccess.PresentStudentIdsAsync(db, session, cancellationToken);
        var pending = new Dictionary<string, StudentWord>();
        foreach (var studentId in studentIds)
        {
            await WordBank.UpsertAsync(db, studentId, item.Word, item.Ipa, item.Meaning, item.Example,
                session.Id, item.Id, cancellationToken, pending, item.LanguageId);
        }
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<PinnedWordResultDto>.Ok(new PinnedWordResultDto(
            ClassroomMaps.Vocabulary(item, false), studentIds));
    }

    private static string? Clip(string? value, int max) =>
        value is { Length: > 0 } && value.Length > max ? value[..max].TrimEnd() : value;
}

public class UnpinSessionWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<UnpinSessionWordCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(UnpinSessionWordCommand request, CancellationToken cancellationToken)
    {
        var item = await db.SessionVocabularyItems
            .Include(v => v.LiveSession).ThenInclude(s => s.Class)
            .FirstOrDefaultAsync(v => v.Id == request.VocabularyItemId && v.LiveSessionId == request.SessionId,
                cancellationToken);
        if (item is null)
            return ServiceResult<object>.NotFound("Word not found.");
        if (item.LiveSession.TeacherUserId != request.CurrentUserId
            && item.LiveSession.Class?.TeacherUserId != request.CurrentUserId)
            return ServiceResult<object>.Forbidden("Only the teacher can unpin words.");

        item.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { id = item.Id, removed = true });
    }
}

public class AddTalkTimeCommandHandler(IUnitOfWork db)
    : IRequestHandler<AddTalkTimeCommand, ServiceResult<TalkTimeDto>>
{
    public async Task<ServiceResult<TalkTimeDto>> Handle(AddTalkTimeCommand request, CancellationToken cancellationToken)
    {
        var participant = await db.LiveSessionParticipants
            .FirstOrDefaultAsync(p => p.LiveSessionId == request.SessionId
                && p.UserId == request.CurrentUserId
                && p.LeftAt == null, cancellationToken);
        if (participant is null)
            return ServiceResult<TalkTimeDto>.NotFound("Not in this session.");

        participant.AddTalkSeconds(request.Seconds);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<TalkTimeDto>.Ok(new TalkTimeDto(request.CurrentUserId, participant.TalkSeconds));
    }
}

public class SubmitSessionFeedbackCommandHandler(IUnitOfWork db)
    : IRequestHandler<SubmitSessionFeedbackCommand, ServiceResult<SessionFeedbackDto>>
{
    public async Task<ServiceResult<SessionFeedbackDto>> Handle(SubmitSessionFeedbackCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionFeedbackDto>.NotFound("Session not found.");
        var joined = await db.LiveSessionParticipants.AnyAsync(
            p => p.LiveSessionId == session.Id && p.UserId == request.CurrentUserId, cancellationToken);
        if (!joined)
            return ServiceResult<SessionFeedbackDto>.Forbidden("Only participants can rate a session.");

        var existing = await db.SessionFeedbacks.FirstOrDefaultAsync(
            f => f.LiveSessionId == session.Id && f.UserId == request.CurrentUserId, cancellationToken);
        try
        {
            if (existing is null)
            {
                existing = SessionFeedback.Create(session.Id, request.CurrentUserId, request.Rating, request.Tags, request.Comment);
                db.SessionFeedbacks.Add(existing);
            }
            else
            {
                existing.Update(request.Rating, request.Tags, request.Comment);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<SessionFeedbackDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<SessionFeedbackDto>.Ok(ClassroomMaps.Feedback(existing));
    }
}

// ─── Word bank ──────────────────────────────────────────────────────────────

public class AddStudentWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<AddStudentWordCommand, ServiceResult<StudentWordDto>>
{
    public async Task<ServiceResult<StudentWordDto>> Handle(AddStudentWordCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var (word, _) = await WordBank.UpsertAsync(db, request.CurrentUserId, request.Word, request.Ipa,
                request.Meaning, request.Example, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<StudentWordDto>.Ok(ClassroomMaps.Word(word, DateTime.UtcNow));
        }
        catch (DomainException ex)
        {
            return ServiceResult<StudentWordDto>.Failed(ex.Message);
        }
    }
}

public class UpdateStudentWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateStudentWordCommand, ServiceResult<StudentWordDto>>
{
    public async Task<ServiceResult<StudentWordDto>> Handle(UpdateStudentWordCommand request, CancellationToken cancellationToken)
    {
        var word = await db.StudentWords.FirstOrDefaultAsync(
            w => w.Id == request.Id && w.UserId == request.CurrentUserId, cancellationToken);
        if (word is null)
            return ServiceResult<StudentWordDto>.NotFound("Word not found.");
        try
        {
            word.Edit(request.Meaning, request.Example, request.Ipa);
        }
        catch (DomainException ex)
        {
            return ServiceResult<StudentWordDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<StudentWordDto>.Ok(ClassroomMaps.Word(word, DateTime.UtcNow));
    }
}

public class ReviewStudentWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<ReviewStudentWordCommand, ServiceResult<StudentWordDto>>
{
    public async Task<ServiceResult<StudentWordDto>> Handle(ReviewStudentWordCommand request, CancellationToken cancellationToken)
    {
        var word = await db.StudentWords.FirstOrDefaultAsync(
            w => w.Id == request.Id && w.UserId == request.CurrentUserId, cancellationToken);
        if (word is null)
            return ServiceResult<StudentWordDto>.NotFound("Word not found.");
        try
        {
            word.Review(request.Result);
        }
        catch (DomainException ex)
        {
            return ServiceResult<StudentWordDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<StudentWordDto>.Ok(ClassroomMaps.Word(word, DateTime.UtcNow));
    }
}

public class DeleteStudentWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteStudentWordCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteStudentWordCommand request, CancellationToken cancellationToken)
    {
        var word = await db.StudentWords.FirstOrDefaultAsync(
            w => w.Id == request.Id && w.UserId == request.CurrentUserId, cancellationToken);
        if (word is null)
            return ServiceResult<object>.NotFound("Word not found.");
        word.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public class SaveSessionWordsCommandHandler(IUnitOfWork db)
    : IRequestHandler<SaveSessionWordsCommand, ServiceResult<WordSaveResultDto>>
{
    public async Task<ServiceResult<WordSaveResultDto>> Handle(SaveSessionWordsCommand request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<WordSaveResultDto>.NotFound("Session not found.");
        var access = await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken);
        if (access is null)
            return ServiceResult<WordSaveResultDto>.Forbidden("You are not part of this class.");

        var query = db.SessionVocabularyItems.Where(v => v.LiveSessionId == session.Id);
        if (request.VocabularyItemId is int vocabId)
            query = query.Where(v => v.Id == vocabId);
        var items = await query.OrderBy(v => v.CreatedAt).ToListAsync(cancellationToken);
        if (request.VocabularyItemId is not null && items.Count == 0)
            return ServiceResult<WordSaveResultDto>.NotFound("Word not found.");

        var added = 0;
        var already = 0;
        var saved = new List<StudentWord>();
        var pending = new Dictionary<string, StudentWord>();
        foreach (var v in items)
        {
            var (word, isNew) = await WordBank.UpsertAsync(db, request.CurrentUserId, v.Word, v.Ipa, v.Meaning,
                v.Example, session.Id, v.Id, cancellationToken, pending, v.LanguageId);
            if (isNew) added++; else already++;
            saved.Add(word);
        }
        await db.SaveChangesAsync(cancellationToken);

        var now = DateTime.UtcNow;
        return ServiceResult<WordSaveResultDto>.Ok(new WordSaveResultDto(
            added, already, saved.Select(w => ClassroomMaps.Word(w, now)).ToList()));
    }
}

// ─── Learning path completion ───────────────────────────────────────────────

public class SetModuleItemCompletionCommandHandler(IUnitOfWork db)
    : IRequestHandler<SetModuleItemCompletionCommand, ServiceResult<ModuleItemCompletionDto>>
{
    public async Task<ServiceResult<ModuleItemCompletionDto>> Handle(SetModuleItemCompletionCommand request, CancellationToken cancellationToken)
    {
        var item = await db.ClassModuleItems
            .Include(i => i.Module)
            .FirstOrDefaultAsync(i => i.Id == request.ModuleItemId, cancellationToken);
        if (item is null || !item.Module.IsPublished)
            return ServiceResult<ModuleItemCompletionDto>.NotFound("Item not found.");

        var classIds = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, request.CurrentUserId, cancellationToken);
        if (!classIds.Contains(item.ClassId))
            return ServiceResult<ModuleItemCompletionDto>.Forbidden("Not enrolled in this class.");

        var existing = await db.ModuleItemCompletions.FirstOrDefaultAsync(
            c => c.ModuleItemId == item.Id && c.UserId == request.CurrentUserId, cancellationToken);

        if (request.Completed && existing is null)
        {
            existing = ModuleItemCompletion.Create(item.Id, request.CurrentUserId);
            db.ModuleItemCompletions.Add(existing);
        }
        else if (!request.Completed && existing is not null)
        {
            existing.Delete(request.CurrentUserId);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ModuleItemCompletionDto>.Ok(new ModuleItemCompletionDto(
            item.Id, request.Completed, request.Completed ? existing?.CompletedAt : null));
    }
}

// ─── Calendar: make-up and cancel ───────────────────────────────────────────

public class CreateMakeupOccurrenceCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier, IClassPlanningWriteScope writes)
    : IRequestHandler<CreateMakeupOccurrenceCommand, ServiceResult<ClassSessionOccurrenceDto>>
{
    public async Task<ServiceResult<ClassSessionOccurrenceDto>> Handle(CreateMakeupOccurrenceCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var courseClass = await db.CourseClasses.Include(c => c.Term).FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassSessionOccurrenceDto>.NotFound("Class not found.");
        var user = await ClassroomAccess.UserWithRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<ClassSessionOccurrenceDto>.NotFound("User not found.");
        if (!RoleNames.HasStaffAccess(user.Role.Name) && courseClass.TeacherUserId != user.Id)
            return ServiceResult<ClassSessionOccurrenceDto>.Forbidden("Only the class teacher or staff can add a make-up session.");

        var startsAt = DateTime.SpecifyKind(request.StartsAtUtc, DateTimeKind.Utc);
        var endsAt = DateTime.SpecifyKind(request.EndsAtUtc, DateTimeKind.Utc);
        if ((endsAt - startsAt).TotalMinutes is < 15 or > 240)
            return ServiceResult<ClassSessionOccurrenceDto>.Failed("A session must last between 15 and 240 minutes.");

        if (courseClass.PlannedSessionCount is int plannedCount)
        {
            if (!courseClass.IsActive || courseClass.Term is null || courseClass.Term.Status == AcademicTermStatus.Closed
                || DateOnly.FromDateTime(startsAt) < courseClass.Term.StartDate
                || DateOnly.FromDateTime(endsAt.AddTicks(-1)) > courseClass.Term.EndDate)
                return ServiceResult<ClassSessionOccurrenceDto>.Conflict("Make-up session must be within an active class's open term.");
            if (courseClass.SessionDurationMinutes is int minutes && endsAt - startsAt != TimeSpan.FromMinutes(minutes))
                return ServiceResult<ClassSessionOccurrenceDto>.Conflict("Make-up duration must match the class session duration.");
            if (await db.ClassSessionOccurrences.CountAsync(o => o.ClassId == courseClass.Id
                && o.Status != OccurrenceStatus.Cancelled, cancellationToken) >= plannedCount)
                return ServiceResult<ClassSessionOccurrenceDto>.Conflict("The class has reached its planned session count.");
            if (await db.ClassSessionOccurrences.AnyAsync(o => o.ClassId == courseClass.Id
                && o.Status != OccurrenceStatus.Cancelled && o.StartsAtUtc < endsAt && startsAt < o.EndsAtUtc, cancellationToken))
                return ServiceResult<ClassSessionOccurrenceDto>.Conflict("A session already overlaps this time.");
        }
        if (await db.ClassSessionOccurrences.IgnoreQueryFilters().AnyAsync(o => o.ClassId == courseClass.Id
            && o.StartsAtUtc == startsAt, cancellationToken))
            return ServiceResult<ClassSessionOccurrenceDto>.Conflict("A historical or existing session already uses this start time.");

        // Teacher double-booking guard (same rule as weekly schedules, applied to concrete sessions).
        if (courseClass.TeacherUserId is int teacherId)
        {
            var clash = await db.ClassSessionOccurrences.AnyAsync(o =>
                    o.Class.TeacherUserId == teacherId
                    && o.Status != OccurrenceStatus.Cancelled
                    && o.StartsAtUtc < endsAt
                    && startsAt < o.EndsAtUtc,
                cancellationToken);
            if (clash)
                return ServiceResult<ClassSessionOccurrenceDto>.Conflict("The teacher already has a session at this time.");
        }

        var maxSeq = await db.ClassSessionOccurrences.IgnoreQueryFilters()
            .Where(o => o.ClassId == courseClass.Id)
            .Select(o => (int?)o.SequenceNo)
            .MaxAsync(cancellationToken) ?? 0;
        if (maxSeq == int.MaxValue)
            return ServiceResult<ClassSessionOccurrenceDto>.Conflict("Session sequence limit reached.");
        var nextSeq = maxSeq + 1;

        ClassSessionOccurrence occurrence;
        try
        {
            occurrence = ClassSessionOccurrence.Create(courseClass.Id, startsAt, endsAt, nextSeq, null,
                string.IsNullOrWhiteSpace(request.Title) ? "جلسهٔ جبرانی" : request.Title, true, user.Id);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassSessionOccurrenceDto>.Failed(ex.Message);
        }

        db.ClassSessionOccurrences.Add(occurrence);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await tx.DisposeAsync();
        await notifier.MakeupSessionAddedAsync(occurrence, courseClass, user.Id);
        return ServiceResult<ClassSessionOccurrenceDto>.Ok(new ClassSessionOccurrenceDto(
            occurrence.Id, occurrence.ClassId, courseClass.Title, occurrence.StartsAtUtc, occurrence.EndsAtUtc,
            occurrence.SequenceNo, occurrence.SourceScheduleId, occurrence.Status.ToString(), occurrence.LiveSessionId,
            occurrence.TitleOverride, occurrence.IsMakeup, DeliveryMode: courseClass.DeliveryMode.ToString()));
    }
}

public class CancelOccurrenceCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier, IClassPlanningWriteScope writes)
    : IRequestHandler<CancelOccurrenceCommand, ServiceResult<ClassSessionOccurrenceDto>>
{
    public async Task<ServiceResult<ClassSessionOccurrenceDto>> Handle(CancelOccurrenceCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var occurrence = await db.ClassSessionOccurrences.Include(o => o.Class)
            .FirstOrDefaultAsync(o => o.Id == request.OccurrenceId, cancellationToken);
        if (occurrence is null)
            return ServiceResult<ClassSessionOccurrenceDto>.NotFound("Session not found.");
        var user = await ClassroomAccess.UserWithRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<ClassSessionOccurrenceDto>.NotFound("User not found.");
        if (!RoleNames.HasStaffAccess(user.Role.Name) && occurrence.Class.TeacherUserId != user.Id)
            return ServiceResult<ClassSessionOccurrenceDto>.Forbidden("Only the class teacher or staff can cancel a session.");
        if (occurrence.LiveSessionId is not null)
            return ServiceResult<ClassSessionOccurrenceDto>.Conflict("A live session already ran for this occurrence.");

        try
        {
            occurrence.Cancel(user.Id);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassSessionOccurrenceDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await tx.DisposeAsync();
        await notifier.SessionCancelledAsync(occurrence, user.Id);
        return ServiceResult<ClassSessionOccurrenceDto>.Ok(new ClassSessionOccurrenceDto(
            occurrence.Id, occurrence.ClassId, occurrence.Class.Title, occurrence.StartsAtUtc, occurrence.EndsAtUtc,
            occurrence.SequenceNo, occurrence.SourceScheduleId, occurrence.Status.ToString(), occurrence.LiveSessionId,
            occurrence.TitleOverride, occurrence.IsMakeup, DeliveryMode: occurrence.Class.DeliveryMode.ToString()));
    }
}

// ─── Library visibility ─────────────────────────────────────────────────────

public class SetLibraryVisibilityCommandHandler(IUnitOfWork db)
    : IRequestHandler<SetLibraryVisibilityCommand, ServiceResult<LibraryAdminItemDto>>
{
    public async Task<ServiceResult<LibraryAdminItemDto>> Handle(SetLibraryVisibilityCommand request, CancellationToken cancellationToken)
    {
        var item = await db.LibraryItems.Include(i => i.UploadedBy)
            .FirstOrDefaultAsync(i => i.Id == request.LibraryItemId, cancellationToken);
        if (item is null)
            return ServiceResult<LibraryAdminItemDto>.NotFound("Library item not found.");
        var user = await ClassroomAccess.UserWithRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<LibraryAdminItemDto>.NotFound("User not found.");
        var isTeacher = user.Role.Name.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase);
        if (!RoleNames.HasStaffAccess(user.Role.Name) && !(isTeacher && item.UploadedByUserId == user.Id))
            return ServiceResult<LibraryAdminItemDto>.Forbidden("Only staff or the uploader can change visibility.");

        try
        {
            item.SetVisibility(request.IsPublic, request.Level, user.Id);
        }
        catch (DomainException ex)
        {
            return ServiceResult<LibraryAdminItemDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);

        var classes = await db.ClassMaterials.AsNoTracking()
            .Where(m => m.LibraryItemId == item.Id)
            .Select(m => new LibraryLinkedClassDto(m.ClassId, m.Class.Title))
            .ToListAsync(cancellationToken);
        return ServiceResult<LibraryAdminItemDto>.Ok(new LibraryAdminItemDto(
            item.Id, item.Title, item.Description, item.MediaType, item.MimeType, item.FilePath, item.Level,
            item.IsPublic, classes, (item.UploadedBy.FirstName + " " + item.UploadedBy.LastName), item.CreatedAt));
    }
}
