namespace LanguageInstitute.Application.Dtos;

// ---------- Public site: courses ----------

public record PublicCourseCardDto(
    int Id,
    string Name,
    string Code,
    string? Description,
    IReadOnlyList<string> Levels,
    IReadOnlyList<string> TeachingModes,
    int? SessionCount,
    int DurationMinutes,
    int Capacity,
    decimal? FeeAmount,
    string? FeeCurrency,
    int OpenClassCount,
    IReadOnlyList<string>? TeacherNames = null,
    DateTime? LastModified = null);

public record PublicCourseTeacherDto(int TeacherProfileId, string FullName, string? Headline, string? PhotoUrl);

public record PublicClassDto(
    int Id,
    string Title,
    string Level,
    string TermName,
    DateOnly TermStartDate,
    DateOnly TermEndDate,
    string? TeacherName,
    int Capacity,
    int SeatsLeft,
    int? TeacherProfileId = null,
    IReadOnlyList<ClassSlotDto>? Slots = null,
    int CourseId = 0,
    string DeliveryMode = "Online",
    string Format = "Group",
    int? SessionCount = null,
    int? DurationMinutes = null,
    string? SyllabusSummary = null,
    decimal? FeeAmount = null,
    string? FeeCurrency = null);

/// <summary>Weekly slot of a class (DayOfWeek: 0 = Sunday … 6 = Saturday; times HH:mm, Tehran local).</summary>
public record ClassSlotDto(int DayOfWeek, string Start, string End);

public record PublicCourseDetailDto(
    int Id,
    string Name,
    string Code,
    string? Description,
    IReadOnlyList<string> Levels,
    IReadOnlyList<string> TeachingModes,
    int? SessionCount,
    int DurationMinutes,
    int Capacity,
    decimal? FeeAmount,
    string? FeeCurrency,
    IReadOnlyList<PublicCourseTeacherDto> Teachers,
    IReadOnlyList<PublicClassDto> OpenClasses,
    RatingSummaryDto? Rating = null,
    IReadOnlyList<PublicReviewDto>? Reviews = null);

public record TeacherLanguageDto(string Language, IReadOnlyList<string> Levels);

public record RatingSummaryDto(double Average, int Count);

public record PublicTeacherCardDto(
    int Id,
    string FullName,
    string? Headline,
    string? PhotoUrl,
    int? YearsOfExperience,
    IReadOnlyList<string> TeachingModes,
    IReadOnlyList<TeacherLanguageDto> Languages,
    RatingSummaryDto Rating,
    int SortOrder = 0,
    DateTime? LastModified = null);

public record TeacherCourseDto(int CourseId, string Name, string Level, bool IsPublicCourse);

public record PublicReviewDto(
    int Id,
    string AuthorName,
    int Rating,
    string Comment,
    DateTime CreatedAt);

public record PublicTeacherDetailDto(
    int Id,
    int UserId,
    string FullName,
    string? Headline,
    string? Bio,
    string? TeachingStyle,
    string? PhotoUrl,
    int? YearsOfExperience,
    IReadOnlyList<string> TeachingModes,
    IReadOnlyList<TeacherLanguageDto> Languages,
    IReadOnlyList<TeacherCourseDto> Courses,
    RatingSummaryDto Rating,
    IReadOnlyList<PublicReviewDto> Reviews,
    string? IntroVideoUrl = null,
    IReadOnlyList<PublicClassDto>? OpenClasses = null,
    IReadOnlyList<int>? RatingBreakdown = null);

/// <summary>Staff view: every Teacher user + profile (if any).</summary>
public record TeacherProfileAdminDto(
    int UserId,
    string FullName,
    string Email,
    bool UserIsActive,
    int? ProfileId,
    string? Headline,
    string? Bio,
    string? TeachingStyle,
    string? PhotoUrl,
    int? YearsOfExperience,
    IReadOnlyList<string> TeachingModes,
    IReadOnlyList<TeacherLanguageDto> Languages,
    bool IsPublished,
    int SortOrder,
    string? IntroVideoUrl = null);

// ---------- Reviews ----------

public record InstituteReviewsDto(RatingSummaryDto Rating, IReadOnlyList<PublicReviewDto> Reviews);

public record MyReviewDto(
    int Id,
    string TargetType,
    int? TeacherUserId,
    int Rating,
    string Comment,
    string Status,
    string? ModerationNote,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public record ReviewEligibilityDto(bool CanReview, string? Reason, MyReviewDto? Existing);

public record ReviewAdminDto(
    int Id,
    string TargetType,
    int? TeacherUserId,
    string? TeacherName,
    int AuthorUserId,
    string AuthorFullName,
    string AuthorDisplayName,
    int Rating,
    string Comment,
    string Status,
    string? ModerationNote,
    DateTime CreatedAt,
    DateTime? ModeratedAt);

// ---------- Placement requests ----------

public record PlacementRequestCreatedDto(int Id, string Status);

public record PlacementRequestDto(
    int Id,
    string FirstName,
    string LastName,
    string Phone,
    string? Email,
    int Age,
    string Language,
    string? CurrentLevel,
    string PreferredMode,
    string? PreferredTime,
    string? Notes,
    string Status,
    string? StaffNote,
    string SmsStatus,
    string? SmsErrorCode,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int? RequestedClassId = null,
    string? RequestedClassTitle = null,
    int? RequestedCourseId = null,
    string? RequestedCourseName = null);

public record ReviewAdminPageDto(
    IReadOnlyList<ReviewAdminDto> Records,
    int TotalCount,
    int PageNumber,
    int PageSize,
    IReadOnlyDictionary<string, int> StatusCounts,
    IReadOnlyDictionary<string, int> TargetCounts)
    : PagedListDto<ReviewAdminDto>(Records, TotalCount, PageNumber, PageSize);

public record PlacementRequestListDto(
    int Total,
    int NewCount,
    IReadOnlyList<PlacementRequestDto> Items,
    int? PageNumber = null,
    int? PageSize = null,
    IReadOnlyDictionary<string, int>? StatusCounts = null);
