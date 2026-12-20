using Common;

namespace LanguageInstitute.Application.Dtos;

// ---------- shared ----------

public record IdResultDto(int Id);

/// <summary>One page of a list. Page numbers start at 1.</summary>
public record PagedListDto<T>(
    IReadOnlyList<T> Records,
    int TotalCount,
    int PageNumber,
    int PageSize);

// ---------- anonymous feedback ----------

public record SiteFeedbackDto(int Id, string Message, DateOnly SubmittedOn);

// ---------- announcement bar ----------

public record AnnouncementBarListDto(
    IReadOnlyList<AnnouncementBarDto> Records,
    int TotalCount,
    int PageNumber,
    int PageSize,
    int NextDisplayOrder) : PagedListDto<AnnouncementBarDto>(Records, TotalCount, PageNumber, PageSize);

public record AnnouncementBarDto(
    int Id,
    bool IsActive,
    string MessageFa,
    string MessageEn,
    string LinkUrl,
    string BackgroundImageUrl,
    string BackgroundColor,
    string TextColor,
    int HeightPx,
    DateTime? StartsAt,
    DateTime? EndsAt,
    int DisplayOrder,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

// ---------- theme ----------

public record ThemeSettingDto(
    int Id,
    bool IsActive,
    string Name,
    string PrimaryColor,
    string SecondaryColor,
    string HighlightColor,
    string NeutralColor,
    string SuccessColor,
    string ErrorColor,
    string WarningColor,
    string InfoColor,
    string SurfaceColor,
    string SurfaceMutedColor,
    string BorderColor,
    string TextColor,
    string TextMutedColor,
    string FontFamily,
    string HeadingFontFamily,
    string BodyTextSize,
    int? BodyTextSizePx,
    string HeadingTextSize,
    int? HeadingTextSizePx,
    int? BodyFontWeight,
    int? HeadingFontWeight,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>An uploaded font. Key is "custom-{id}", the value a theme stores in FontFamily / HeadingFontFamily.</summary>
public record CustomFontDto(
    int Id,
    bool IsActive,
    string Key,
    string NameFa,
    string NameEn,
    string Category,
    string FileUrl,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

// ---------- FAQ ----------

public record FaqPageDto(
    IReadOnlyList<FaqDto> Records,
    int TotalCount,
    int PageNumber,
    int PageSize,
    IReadOnlyList<int>? DisplayOrderIds = null,
    int? PublishedCount = null) : PagedListDto<FaqDto>(Records, TotalCount, PageNumber, PageSize);

public record FaqDto(
    int Id,
    bool IsActive,
    string Question,
    string Answer,
    int DisplayOrder,
    DateTime? LastModified = null);

// ---------- contact requests ----------

public record ContactRequestDto(
    int Id,
    bool IsActive,
    string FirstName,
    string LastName,
    string PhoneNumber,
    string? Email,
    string? Address,
    string? PreferredContactTime,
    string? Message,
    bool IsReviewed,
    string? AdminNote,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public record ContactRequestListDto(
    IReadOnlyList<ContactRequestDto> Records,
    int TotalCount,
    int PageNumber,
    int PageSize,
    int UnreviewedCount);

// ---------- backup ----------

public class BackupFileDto
{
    public string FileName { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>database (plain .sql) | full (manual zip) | auto (scheduled zip) | pre-restore (safety zip).</summary>
    public string Kind { get; set; } = "database";
}

public class BackupListDto
{
    public List<BackupFileDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public long TotalBytes { get; set; }
}

public class BackupSettingsDto
{
    public bool AutoEnabled { get; set; }

    /// <summary>Hour of day (0-23, UTC) at which the scheduled backup runs. 23 UTC is 02:30 in Tehran.</summary>
    public int HourUtc { get; set; } = 23;

    /// <summary>How many scheduled backups to keep.</summary>
    public int KeepCount { get; set; } = 7;

    public DateTime? LastAutoBackupUtc { get; set; }

    /// <summary>Last failed scheduled run (cleared by the next success).</summary>
    public DateTime? LastAutoErrorUtc { get; set; }
    public string? LastAutoError { get; set; }

    /// <summary>Key of <see cref="LastAutoError"/> in the frontend's error dictionary.</summary>
    public string? LastAutoErrorCode => ErrorCatalog.KeyOf(LastAutoError).Code;

    /// <summary>When someone last downloaded a full backup (off-server copy reminder).</summary>
    public DateTime? LastDownloadedUtc { get; set; }
}

public class RestoreResultDto
{
    public string SafetyBackupFileName { get; set; } = string.Empty;
    public int RestoredFileCount { get; set; }
}
