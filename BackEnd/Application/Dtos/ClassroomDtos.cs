using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Application.Dtos;

// ─── Live classroom: agenda, vocabulary, summary, feedback ──────────────────

public record AgendaStepDto(int Id, int SortOrder, string Title, int Minutes);

public record SessionAgendaDto(
    int SessionId,
    string? Topic,
    List<AgendaStepDto> Steps,
    int? CurrentIndex,
    DateTime? StepStartedAt);

public record SessionVocabularyDto(
    int Id,
    int LiveSessionId,
    string Word,
    string? Ipa,
    string? PartOfSpeech,
    string? Meaning,
    string? Example,
    DateTime CreatedAt,
    bool SavedByMe,
    int LanguageId = 1);

/// <summary>A grammar lesson pinned in a session; content comes from the lesson itself (edits show up in class).</summary>
public record SessionGrammarDto(
    int Id,
    int LiveSessionId,
    int GrammarLessonId,
    string Title,
    string Slug,
    string Level,
    string Summary,
    string? ContentMd,
    bool IsPublished,
    DateTime CreatedAt,
    bool SavedByMe,
    int LanguageId = 1);

/// <summary>One lesson in a student's "My grammar" list.</summary>
public record StudentGrammarDto(
    int Id,
    int GrammarLessonId,
    string Title,
    string Slug,
    string Level,
    string Summary,
    bool IsPublished,
    int ReadMinutes,
    int? SourceSessionId,
    DateTime CreatedAt,
    int LanguageId = 1);

public record GrammarSaveResultDto(int Added, int AlreadySaved);

public record LobbyPersonDto(int UserId, string FullName, bool IsTeacher);

/// <summary>Pre-join card: who is inside, today's plan, homework due for the viewer.</summary>
public record SessionLobbyDto(
    int SessionId,
    int ClassId,
    string ClassTitle,
    string Level,
    string? CourseName,
    int TeacherUserId,
    string TeacherName,
    string Status,
    DateTime StartedAt,
    DateTime? OccurrenceStartsAtUtc,
    DateTime? OccurrenceEndsAtUtc,
    int? SequenceNo,
    int? TotalSessions,
    bool WaitingRoomEnabled,
    bool LockJoin,
    SessionAgendaDto Agenda,
    List<LobbyPersonDto> Inside,
    List<HomeworkInboxItemDto> HomeworkDue,
    int WordsDue,
    bool MidcourseSurveyRequired = false);

public record SessionFeedbackDto(int Rating, IReadOnlyList<string> Tags, string? Comment, DateTime CreatedAt);

/// <summary>After-class summary for one participant.</summary>
public record SessionSummaryDto(
    int SessionId,
    int ClassId,
    string ClassTitle,
    string Level,
    string TeacherName,
    string Status,
    DateTime StartedAt,
    DateTime? EndedAt,
    int? SequenceNo,
    int? TotalSessions,
    string? Topic,
    int PresentMinutes,
    int SessionMinutes,
    string? SuggestedAttendance,
    int TalkMinutes,
    int? PreviousTalkMinutes,
    List<SessionVocabularyDto> Words,
    int WordsSaved,
    List<ClassAssignmentDto> Homework,
    DateTime? NextSessionStartsAtUtc,
    SessionFeedbackDto? MyFeedback);

/// <summary>Teacher / director view of the ratings a session received.</summary>
public record SessionFeedbackReportDto(
    int SessionId,
    int Count,
    double Average,
    List<FeedbackTagCountDto> Tags,
    List<string> Comments);

public record FeedbackTagCountDto(string Tag, int Count);

// ─── Word bank (flashcards) ─────────────────────────────────────────────────

public record StudentWordDto(
    int Id,
    string Word,
    string? Ipa,
    string? Meaning,
    string? Example,
    int Box,
    DateTime DueAt,
    bool IsDue,
    int ReviewCount,
    DateTime? LastReviewedAt,
    int? SourceSessionId,
    DateTime CreatedAt,
    int LanguageId = 1);

public record WordBankStatsDto(int Total, int DueCount, int MasteredCount, int AddedThisWeek);

public record WordBankDto(WordBankStatsDto Stats, List<StudentWordDto> Items);

public record WordSaveResultDto(int Added, int AlreadySaved, List<StudentWordDto> Words);

// ─── Dashboards & search ────────────────────────────────────────────────────

public record SearchHitDto(string Kind, int Id, string Title, string? Subtitle, string Url);

public record SearchResultDto(string Query, List<SearchHitDto> Hits);

public record StaffSessionRowDto(
    int OccurrenceId,
    int ClassId,
    string ClassTitle,
    string Level,
    string? TeacherName,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Status,
    int? LiveSessionId,
    bool IsLive,
    int Online,
    int Enrolled,
    string DeliveryMode = "Online");

public record StaffClassFillDto(int ClassId, string Title, string Level, int Capacity, int Active, int Waitlist);

public record StaffDebtorDto(
    int StudentUserId,
    string StudentName,
    string? Phone,
    decimal Remaining,
    int DaysOverdue,
    int InvoiceId,
    string? ClassTitle);

public record StaffDashboardDto(
    string Currency,
    int ActiveEnrollments,
    int ActivatedThisWeek,
    int OpenClasses,
    int AvgFillPercent,
    int NewPlacementRequests,
    DateTime? OldestNewPlacementAt,
    int OverdueInvoices,
    decimal OverdueAmount,
    List<StaffSessionRowDto> TodaySessions,
    List<PlacementRequestDto> NewRequests,
    List<StaffClassFillDto> AlmostFull,
    List<StaffDebtorDto> TopDebtors);

public record TeacherSessionDto(
    int OccurrenceId,
    int ClassId,
    string ClassTitle,
    string Level,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    int SequenceNo,
    int TotalSessions,
    string Status,
    int? LiveSessionId,
    bool IsLive,
    int StudentCount,
    int WaitlistCount,
    string? Topic,
    bool AttendancePending,
    bool IsMakeup,
    string DeliveryMode = "Online");

public record TeacherTodoDto(string Kind, string Title, string Subtitle, int ClassId, int? TargetId, int Count);

public record TeacherClassCardDto(
    int ClassId,
    string Title,
    string Level,
    string? CourseName,
    string? TermName,
    int Capacity,
    int ActiveCount,
    int? AvgAttendancePercent,
    List<string> Slots,
    int UngradedCount,
    bool IsLive,
    int? LiveSessionId,
    string DeliveryMode = "Online",
    string Format = "Group");

public record TeacherDashboardDto(
    List<TeacherSessionDto> Today,
    TeacherSessionDto? Next,
    List<TeacherTodoDto> Todo,
    List<TeacherClassCardDto> Classes);

// ─── Public site: schedule & library catalog ────────────────────────────────

public record PublicScheduleItemDto(
    int OccurrenceId,
    int ClassId,
    string ClassTitle,
    string Level,
    int? CourseId,
    string? CourseName,
    string? TeacherName,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    int Capacity,
    int SeatsLeft,
    bool IsLive,
    string DeliveryMode = "Online",
    string Format = "Group", int? ProgramId = null, string? ProgramName = null);

public record PublicScheduleDto(
    DateTime FromUtc,
    DateTime ToUtc,
    string? TermName,
    List<PublicScheduleItemDto> Items);

public record LibraryCatalogItemDto(
    int Id,
    string Title,
    string? Description,
    MediaType MediaType,
    string MimeType,
    string? Level,
    bool IsPublic,
    bool CanOpen,
    List<string> ClassTitles,
    string UploadedByName,
    DateTime CreatedAt,
    string? FilePath,
    long? SizeBytes = null);

public record LibraryAdminItemDto(
    int Id,
    string Title,
    string? Description,
    MediaType MediaType,
    string MimeType,
    string FilePath,
    string? Level,
    bool IsPublic,
    List<LibraryLinkedClassDto> Classes,
    string UploadedByName,
    DateTime CreatedAt,
    long? SizeBytes = null);

public record LibraryLinkedClassDto(int ClassId, string Title);

// ─── Grammar practice ───────────────────────────────────────────────────────

public record GrammarPracticeDto(int Id, int SortOrder, string Prompt, List<string> Options, int CorrectIndex, string? Explanation);

public record GrammarNeighborDto(string Slug, string Title, string Level);

public record GrammarPracticeInput(string Prompt, IReadOnlyList<string> Options, int CorrectIndex, string? Explanation);

/// <summary>A file in the live room's Files panel (a library item linked to the class).</summary>
public record SessionFileDto(
    int Id,
    string Title,
    string MediaType,
    string MimeType,
    int UploadedByUserId,
    string UploadedByName,
    DateTime CreatedAt,
    /// <summary>Audio/video: Unchecked/Converting while a copy for every device is being made, then Ready (or Failed).</summary>
    string PlaybackStatus = "Ready");

// ─── Class recordings ───────────────────────────────────────────────────────

public record SessionRecordingDto(
    int Id,
    int SessionId,
    DateTime StartedAt,
    DateTime? EndedAt,
    string Status,
    string MimeType,
    long SizeBytes,
    int DurationSeconds,
    string? FailureReason);

/// <summary>Start / finish result: the recording and its session (whose RecordingStatus drives the room's "recording" chip).</summary>
public record SessionRecordingChangeDto(SessionRecordingDto Recording, LiveSessionDto Session);

public record SessionRecordingChunkDto(int Id, long SizeBytes);

public record SessionRecordingListItemDto(
    int Id,
    int SessionId,
    int ClassId,
    string ClassTitle,
    string ClassLevel,
    string TeacherName,
    DateTime SessionStartedAt,
    DateTime StartedAt,
    DateTime? EndedAt,
    string Status,
    string MimeType,
    long SizeBytes,
    int DurationSeconds,
    string? FailureReason);

public record SessionRecordingFileDto(string RelativePath, string MimeType, string DownloadName);
