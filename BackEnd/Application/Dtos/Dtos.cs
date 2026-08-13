using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Application.Dtos;

public record AuthTokensDto(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAt,
    bool MustChangePassword);

public record UserDto(
    int Id,
    string Email,
    string FullName,
    string? Phone,
    string Role,
    bool IsActive,
    bool MustChangePassword);

public record IceServerDto(string Urls, string? Username, string? Credential);

public record IceServersDto(IReadOnlyList<IceServerDto> IceServers);

public record RoleDto(int Id, string Name);

public record CourseClassDto(
    int Id,
    string Title,
    string Level,
    int Capacity,
    int? TeacherUserId,
    string? TeacherName,
    bool IsActive,
    int EnrollmentCount,
    int TermId,
    string? TermName,
    string? TermCode,
    int? CourseId = null,
    string? CourseName = null);

public record MyClassDto(
    int Id,
    string Title,
    string Level,
    int Capacity,
    int? TeacherUserId,
    string? TeacherName,
    bool IsActive,
    int EnrollmentCount,
    bool IsLive,
    int? SessionId,
    int TermId,
    string? TermName);

public record ClassEnrollmentDto(
    int Id,
    int ClassId,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string Status,
    DateTime EnrolledAt,
    DateTime? ActivatedAt,
    DateTime? DroppedAt,
    string? Notes);

public record EnrollmentStatusChangeDto(
    int Id,
    int EnrollmentId,
    string? FromStatus,
    string ToStatus,
    string? Note,
    DateTime ChangedAt,
    int? ChangedBy);

public record ClassScheduleDto(
    int Id,
    int ClassId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription);

public record ClassSessionOccurrenceDto(
    int Id,
    int ClassId,
    string? ClassTitle,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    int SequenceNo,
    int? SourceScheduleId,
    string Status,
    int? LiveSessionId,
    string? TitleOverride,
    bool IsMakeup);

public record GenerateOccurrencesResultDto(
    int ClassId,
    int WeeksAhead,
    DateOnly FromDateUtc,
    DateOnly ToDateExclusiveUtc,
    int CreatedCount,
    int ExistingSkippedCount,
    List<ClassSessionOccurrenceDto> Occurrences);

public record LiveSessionDto(
    int Id,
    int ClassId,
    string ClassTitle,
    int TeacherUserId,
    string TeacherName,
    string Status,
    DateTime StartedAt,
    DateTime? EndedAt,
    int MaxParticipants,
    string RoomCode,
    int ActiveParticipantCount);

public record LiveSessionParticipantDto(
    int Id,
    int LiveSessionId,
    int UserId,
    string FullName,
    bool HasAudio,
    bool HasVideo,
    DateTime JoinedAt,
    DateTime? LeftAt);

public record LibraryItemDto(
    int Id,
    string Title,
    string? Description,
    MediaType MediaType,
    string FilePath,
    string MimeType,
    int UploadedByUserId,
    string UploadedByName,
    DateTime CreatedAt);

public record GrammarLessonListDto(
    int Id,
    string Title,
    string Slug,
    string Summary,
    string Level,
    bool IsPublished);

public record GrammarLessonDto(
    int Id,
    string Title,
    string Slug,
    string Summary,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    string Level,
    bool IsPublished);

public record ChatMessageDto(
    int Id,
    int LiveSessionId,
    int UserId,
    string UserName,
    string Body,
    DateTime SentAt);

public record ClassMaterialDto(int Id, int ClassId, int LibraryItemId, string LibraryItemTitle);

public record AcademicTermDto(
    int Id,
    string Name,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status);

public record ProgramDto(
    int Id,
    string Name,
    string Code,
    string? Description,
    bool IsActive,
    int CourseCount);

public record CourseDto(
    int Id,
    int ProgramId,
    string ProgramName,
    string ProgramCode,
    string Name,
    string LevelCode,
    int DefaultCapacity,
    int? DefaultSessionCount,
    int DefaultDurationMinutes,
    string? SyllabusSummary,
    bool IsActive);
