using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.SiteContent;

/// <summary>
/// FAQ list. Visitors only ever get published questions; staff see drafts too unless <paramref name="OnlyActives"/> is true.
/// </summary>
public record GetFaqsQuery(int? Page, int? PageSize, string? Q, bool? OnlyActives, bool IncludeDrafts, bool Newest = false, bool? Published = null)
    : IRequest<ServiceResult<FaqPageDto>>;

public record GetFaqByIdQuery(int Id, bool IncludeDrafts) : IRequest<ServiceResult<FaqDto>>;

/// <summary>Anonymous feedback, newest first. A page past the end returns the last page.</summary>
public record GetSiteFeedbackQuery(int? Page, int? PageSize) : IRequest<ServiceResult<PagedListDto<SiteFeedbackDto>>>;

/// <summary>Contact requests, newest first; optionally only reviewed or only new ones.</summary>
public record GetContactRequestsQuery(int? Page, int? PageSize, string? Q, bool? IsReviewed)
    : IRequest<ServiceResult<ContactRequestListDto>>;

public record GetContactRequestByIdQuery(int Id) : IRequest<ServiceResult<ContactRequestDto>>;

/// <summary>The bar the public site should show right now. Data is null when there is none (not an error).</summary>
public record GetCurrentAnnouncementBarQuery : IRequest<ServiceResult<AnnouncementBarDto>>;

public record GetAnnouncementBarsQuery(int? Page, int? PageSize, string? Q, bool? OnlyActives)
    : IRequest<ServiceResult<AnnouncementBarListDto>>;

public record GetAnnouncementBarByIdQuery(int Id) : IRequest<ServiceResult<AnnouncementBarDto>>;

/// <summary>The live theme the site paints itself with (404 when no theme is active).</summary>
public record GetActiveThemeSettingQuery : IRequest<ServiceResult<ThemeSettingDto>>;

public record GetThemeSettingsQuery(int? Page, int? PageSize, string? Q, bool? OnlyActives)
    : IRequest<ServiceResult<PagedListDto<ThemeSettingDto>>>;

public record GetThemeSettingByIdQuery(int Id) : IRequest<ServiceResult<ThemeSettingDto>>;

// ---------- custom fonts ----------

/// <summary>Active uploaded fonts; public (the site paints @font-face rules from it).</summary>
public record GetPublicCustomFontsQuery : IRequest<ServiceResult<List<CustomFontDto>>>;

public record GetCustomFontsQuery(int? Page, int? PageSize, string? Q, bool? OnlyActives)
    : IRequest<ServiceResult<PagedListDto<CustomFontDto>>>;

public record GetCustomFontByIdQuery(int Id) : IRequest<ServiceResult<CustomFontDto>>;
