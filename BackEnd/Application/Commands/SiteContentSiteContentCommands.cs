using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.SiteContent;

// ---------- FAQ ----------

/// <summary>Staff add a question. Without a display order it goes to the end of the list.</summary>
public record CreateFaqCommand(
    string Question,
    string Answer,
    int? DisplayOrder,
    bool? IsActive,
    int CurrentUserId) : IRequest<ServiceResult<FaqDto>>;

public record UpdateFaqCommand(
    int Id,
    string? Question,
    string? Answer,
    int? DisplayOrder,
    int CurrentUserId) : IRequest<ServiceResult<FaqDto>>;

/// <summary>Publish / unpublish.</summary>
public record SetFaqActiveCommand(int Id, bool IsActive, int CurrentUserId) : IRequest<ServiceResult<FaqDto>>;

/// <summary>New order of the whole list: the first id gets display order 1, and so on.</summary>
public record ReorderFaqsCommand(IReadOnlyList<int> Ids, int CurrentUserId) : IRequest<ServiceResult<List<FaqDto>>>;

public record DeleteFaqCommand(int Id, int CurrentUserId) : IRequest<ServiceResult<IdResultDto>>;

// ---------- anonymous feedback ----------

/// <summary>
/// An anonymous suggestion or criticism. Takes no user id on purpose. <paramref name="Website"/> is a honeypot that
/// people never fill.
/// </summary>
public record CreateSiteFeedbackCommand(string? Message, string? Website) : IRequest<ServiceResult<IdResultDto>>;

// ---------- contact requests ----------

/// <summary>Anonymous visitor leaves a message. <paramref name="Website"/> is a honeypot that people never fill.</summary>
public record CreateContactRequestCommand(
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Address,
    string? PreferredContactTime,
    string? Message,
    string? Website,
    int? CurrentUserId) : IRequest<ServiceResult<IdResultDto>>;

/// <summary>Staff corrections plus the reviewed flag and note. Null keeps a value.</summary>
public record UpdateContactRequestCommand(
    int Id,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Address,
    string? PreferredContactTime,
    string? Message,
    bool? IsReviewed,
    string? AdminNote,
    int CurrentUserId) : IRequest<ServiceResult<ContactRequestDto>>;

public record DeleteContactRequestCommand(int Id, int CurrentUserId) : IRequest<ServiceResult<IdResultDto>>;

// ---------- announcement bar ----------

public record CreateAnnouncementBarCommand(
    string? MessageFa,
    string? MessageEn,
    string? LinkUrl,
    string? BackgroundColor,
    string? TextColor,
    int? HeightPx,
    DateTime? StartsAt,
    DateTime? EndsAt,
    int? DisplayOrder,
    bool? IsActive,
    SiteImageUpload? BackgroundImage,
    int CurrentUserId) : IRequest<ServiceResult<AnnouncementBarDto>>;

public record UpdateAnnouncementBarCommand(
    int Id,
    string? MessageFa,
    string? MessageEn,
    string? LinkUrl,
    string? BackgroundColor,
    string? TextColor,
    int? HeightPx,
    DateTime? StartsAt,
    DateTime? EndsAt,
    int? DisplayOrder,
    bool? IsActive,
    bool RemoveBackgroundImage,
    SiteImageUpload? BackgroundImage,
    int CurrentUserId) : IRequest<ServiceResult<AnnouncementBarDto>>;

/// <summary>Show / hide.</summary>
public record SetAnnouncementBarActiveCommand(int Id, bool IsActive, int CurrentUserId)
    : IRequest<ServiceResult<AnnouncementBarDto>>;

public record DeleteAnnouncementBarCommand(int Id, int CurrentUserId) : IRequest<ServiceResult<IdResultDto>>;

// ---------- theme ----------

/// <summary>A new theme starts inactive so the site never changes by accident; activating is a separate step.</summary>
public record CreateThemeSettingCommand(
    string? Name,
    string? PrimaryColor,
    string? SecondaryColor,
    string? HighlightColor,
    string? NeutralColor,
    string? SuccessColor,
    string? ErrorColor,
    string? WarningColor,
    string? InfoColor,
    string? SurfaceColor,
    string? SurfaceMutedColor,
    string? BorderColor,
    string? TextColor,
    string? TextMutedColor,
    string? FontFamily,
    string? HeadingFontFamily,
    string? BodyTextSize,
    int? BodyTextSizePx,
    string? HeadingTextSize,
    int? HeadingTextSizePx,
    int? BodyFontWeight,
    int? HeadingFontWeight,
    int CurrentUserId) : IRequest<ServiceResult<ThemeSettingDto>>;

public record UpdateThemeSettingCommand(
    int Id,
    string? Name,
    string? PrimaryColor,
    string? SecondaryColor,
    string? HighlightColor,
    string? NeutralColor,
    string? SuccessColor,
    string? ErrorColor,
    string? WarningColor,
    string? InfoColor,
    string? SurfaceColor,
    string? SurfaceMutedColor,
    string? BorderColor,
    string? TextColor,
    string? TextMutedColor,
    string? FontFamily,
    string? HeadingFontFamily,
    string? BodyTextSize,
    int? BodyTextSizePx,
    string? HeadingTextSize,
    int? HeadingTextSizePx,
    int? BodyFontWeight,
    int? HeadingFontWeight,
    int CurrentUserId) : IRequest<ServiceResult<ThemeSettingDto>>;

/// <summary>Activating a theme deactivates every other one (exactly one live theme).</summary>
public record SetThemeSettingActiveCommand(int Id, bool IsActive, int CurrentUserId)
    : IRequest<ServiceResult<ThemeSettingDto>>;

public record DeleteThemeSettingCommand(int Id, int CurrentUserId) : IRequest<ServiceResult<IdResultDto>>;

// ---------- custom fonts ----------

/// <summary>Uploads a font for the theme studio. The file is validated (type, size, signature) by the media store.</summary>
public record CreateCustomFontCommand(
    string? NameFa,
    string? NameEn,
    string? Category,
    SiteImageUpload? FontFile,
    int CurrentUserId) : IRequest<ServiceResult<CustomFontDto>>;

public record UpdateCustomFontCommand(
    int Id,
    string? NameFa,
    string? NameEn,
    string? Category,
    SiteImageUpload? FontFile,
    int CurrentUserId) : IRequest<ServiceResult<CustomFontDto>>;

/// <summary>A font used by the active theme cannot be switched off.</summary>
public record SetCustomFontActiveCommand(int Id, bool IsActive, int CurrentUserId)
    : IRequest<ServiceResult<CustomFontDto>>;

/// <summary>A font used by the active theme cannot be deleted.</summary>
public record DeleteCustomFontCommand(int Id, int CurrentUserId) : IRequest<ServiceResult<IdResultDto>>;
