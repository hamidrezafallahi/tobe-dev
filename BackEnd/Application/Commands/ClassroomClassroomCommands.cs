using Common;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;

namespace LanguageInstitute.Application.Features.Classroom;

public record AgendaStepInput(string Title, int Minutes);

/// <summary>Teacher replaces the lesson plan of a live session (before or during class).</summary>
public record SetSessionAgendaCommand(int SessionId, int CurrentUserId, string? Topic, IReadOnlyList<AgendaStepInput>? Steps)
    : IRequest<ServiceResult<SessionAgendaDto>>;

/// <summary>Teacher moves the class to an agenda step (null = lesson not started).</summary>
public record SetAgendaStepCommand(int SessionId, int CurrentUserId, int? Index)
    : IRequest<ServiceResult<SessionAgendaDto>>;

/// <summary>
/// Teacher pins a word for the room. With <paramref name="VocabularyWordId"/> the word and its details are copied from the
/// word list and the typed fields are ignored.
/// </summary>
public record PinSessionWordCommand(
    int SessionId,
    int CurrentUserId,
    string Word,
    string? Ipa,
    string? PartOfSpeech,
    string? Meaning,
    string? Example,
    int? VocabularyWordId = null,
    int? LanguageId = null) : IRequest<ServiceResult<PinnedWordResultDto>>;

public record PinnedWordResultDto(SessionVocabularyDto Word, IReadOnlyList<int> AutoSavedForUserIds);

public record UnpinSessionWordCommand(int SessionId, int CurrentUserId, int VocabularyItemId)
    : IRequest<ServiceResult<object>>;

/// <summary>Client-measured speaking seconds for the caller (hub, every few seconds).</summary>
public record AddTalkTimeCommand(int SessionId, int CurrentUserId, int Seconds) : IRequest<ServiceResult<TalkTimeDto>>;

public record TalkTimeDto(int UserId, int TalkSeconds);

public record SubmitSessionFeedbackCommand(int SessionId, int CurrentUserId, int Rating, IReadOnlyList<string>? Tags, string? Comment)
    : IRequest<ServiceResult<SessionFeedbackDto>>;

// ─── Word bank ──────────────────────────────────────────────────────────────

public record AddStudentWordCommand(int CurrentUserId, string Word, string? Meaning, string? Ipa, string? Example)
    : IRequest<ServiceResult<StudentWordDto>>;

public record UpdateStudentWordCommand(int CurrentUserId, int Id, string? Meaning, string? Example, string? Ipa)
    : IRequest<ServiceResult<StudentWordDto>>;

public record ReviewStudentWordCommand(int CurrentUserId, int Id, WordReviewResult Result)
    : IRequest<ServiceResult<StudentWordDto>>;

public record DeleteStudentWordCommand(int CurrentUserId, int Id) : IRequest<ServiceResult<object>>;

/// <summary>Save one pinned word (VocabularyItemId set) or every pinned word of a session into the caller's word bank.</summary>
public record SaveSessionWordsCommand(int CurrentUserId, int SessionId, int? VocabularyItemId)
    : IRequest<ServiceResult<WordSaveResultDto>>;

// ─── Learning path ──────────────────────────────────────────────────────────

public record SetModuleItemCompletionCommand(int CurrentUserId, int ModuleItemId, bool Completed)
    : IRequest<ServiceResult<ModuleItemCompletionDto>>;

public record ModuleItemCompletionDto(int ModuleItemId, bool Completed, DateTime? CompletedAt);

// ─── Calendar ───────────────────────────────────────────────────────────────

/// <summary>Teacher (own class) or staff adds a make-up session outside the weekly schedule.</summary>
public record CreateMakeupOccurrenceCommand(
    int CurrentUserId,
    int ClassId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string? Title) : IRequest<ServiceResult<ClassSessionOccurrenceDto>>;

public record CancelOccurrenceCommand(int CurrentUserId, int OccurrenceId) : IRequest<ServiceResult<ClassSessionOccurrenceDto>>;

// ─── Library visibility ─────────────────────────────────────────────────────

public record SetLibraryVisibilityCommand(int CurrentUserId, int LibraryItemId, bool IsPublic, string? Level)
    : IRequest<ServiceResult<LibraryAdminItemDto>>;

/// <summary>Anyone in the live room adds a file (already saved to disk) to the class files.</summary>
public record AddSessionFileCommand(
    int SessionId,
    int CurrentUserId,
    string Title,
    LanguageInstitute.Domain.Enums.MediaType MediaType,
    string FilePath,
    string MimeType) : IRequest<ServiceResult<SessionFileDto>>;

/// <summary>Teacher removes a file from the class files.</summary>
public record RemoveSessionFileCommand(int SessionId, int CurrentUserId, int LibraryItemId) : IRequest<ServiceResult<object>>;
