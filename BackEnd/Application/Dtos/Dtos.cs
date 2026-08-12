using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Application.Dtos;

public record AuthTokensDto(string AccessToken, string RefreshToken, DateTime AccessTokenExpiresAt);

public record UserDto(int Id, string Email, string FullName, string? Phone, string Role, bool IsActive);

public record RoleDto(int Id, string Name);

public record CourseClassDto(
    int Id,
    string Title,
    string Level,
    int Capacity,
    int? TeacherUserId,
    string? TeacherName,
    bool IsActive,
    int EnrollmentCount);

public record ClassEnrollmentDto(int Id, int ClassId, int StudentUserId, string StudentName, string StudentEmail);

public record ClassScheduleDto(
    int Id,
    int ClassId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription);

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
