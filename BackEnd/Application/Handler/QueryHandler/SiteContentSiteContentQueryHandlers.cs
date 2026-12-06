using Common;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.SiteContent;

public class GetFaqsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetFaqsQuery, ServiceResult<FaqPageDto>>
{
    public async Task<ServiceResult<FaqPageDto>> Handle(GetFaqsQuery request, CancellationToken cancellationToken)
    {
        var (page, size) = SiteContentMap.Paging(request.Page, request.PageSize);
        IQueryable<Faq> query = db.Faqs;

        if (!request.IncludeDrafts || request.OnlyActives == true)
            query = query.Where(f => f.IsActive);
        else if (request.Published is bool published)
            query = query.Where(f => f.IsActive == published);

        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var q = request.Q.Trim();
            query = query.Where(f => f.Question.Contains(q) || f.Answer.Contains(q));
        }

        var total = await query.CountAsync(cancellationToken);
        page = Math.Min(page, total == 0 ? 1 : (total - 1) / size + 1);
        var ordered = request.Newest
            ? query.OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id)
            : query.OrderBy(f => f.DisplayOrder).ThenBy(f => f.Id);
        var rows = await ordered
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        if (!request.IncludeDrafts || !request.Newest)
            return ServiceResult<FaqPageDto>.Ok(new(rows.Select(SiteContentMap.ToDto).ToList(), total, page, size));

        var displayOrderIds = await db.Faqs.OrderBy(f => f.DisplayOrder).ThenBy(f => f.Id)
            .Select(f => f.Id).ToListAsync(cancellationToken);
        var publishedCount = await db.Faqs.CountAsync(f => f.IsActive, cancellationToken);
        return ServiceResult<FaqPageDto>.Ok(
            new(rows.Select(SiteContentMap.ToDto).ToList(), total, page, size, displayOrderIds, publishedCount));
    }
}

public class GetFaqByIdQueryHandler(IUnitOfWork db) : IRequestHandler<GetFaqByIdQuery, ServiceResult<FaqDto>>
{
    public async Task<ServiceResult<FaqDto>> Handle(GetFaqByIdQuery request, CancellationToken cancellationToken)
    {
        var faq = await db.Faqs.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (faq is null || (!faq.IsActive && !request.IncludeDrafts))
            return ServiceResult<FaqDto>.NotFound("FAQ not found.");
        return ServiceResult<FaqDto>.Ok(SiteContentMap.ToDto(faq));
    }
}

public class GetSiteFeedbackQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSiteFeedbackQuery, ServiceResult<PagedListDto<SiteFeedbackDto>>>
{
    public async Task<ServiceResult<PagedListDto<SiteFeedbackDto>>> Handle(GetSiteFeedbackQuery request, CancellationToken cancellationToken)
    {
        var (requested, size) = SiteContentMap.Paging(request.Page, request.PageSize);
        var total = await db.SiteFeedback.CountAsync(cancellationToken);

        // A page past the end (a stale link, or rows removed from the database) shows the last page, not an empty one.
        var lastPage = Math.Max(1, (int)Math.Ceiling(total / (double)size));
        var page = Math.Min(requested, lastPage);

        // Id is unique and only grows, so the newest row is always first and the order never ties.
        var rows = await db.SiteFeedback
            .OrderByDescending(f => f.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return ServiceResult<PagedListDto<SiteFeedbackDto>>.Ok(
            new PagedListDto<SiteFeedbackDto>(rows.Select(SiteContentMap.ToDto).ToList(), total, page, size));
    }
}

public class GetContactRequestsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetContactRequestsQuery, ServiceResult<ContactRequestListDto>>
{
    public async Task<ServiceResult<ContactRequestListDto>> Handle(GetContactRequestsQuery request, CancellationToken cancellationToken)
    {
        var (page, size) = SiteContentMap.Paging(request.Page, request.PageSize);
        IQueryable<ContactRequest> query = db.ContactRequests;

        if (request.IsReviewed is bool reviewed)
            query = query.Where(c => c.IsReviewed == reviewed);

        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var q = ToLatinDigits(request.Q.Trim());
            query = query.Where(c =>
                c.FirstName.Contains(q)
                || c.LastName.Contains(q)
                || (c.FirstName + " " + c.LastName).Contains(q)
                || c.PhoneNumber.Contains(q)
                || (c.Email != null && c.Email.Contains(q)));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
        var unreviewed = await db.ContactRequests.CountAsync(c => !c.IsReviewed, cancellationToken);

        return ServiceResult<ContactRequestListDto>.Ok(new ContactRequestListDto(
            rows.Select(SiteContentMap.ToDto).ToList(), total, page, size, unreviewed));
    }

    /// <summary>Persian/Arabic digits in a search box become Latin so phone numbers match.</summary>
    private static string ToLatinDigits(string value) =>
        string.Concat(value.Select(ch => ch switch
        {
            >= '۰' and <= '۹' => (char)('0' + (ch - '۰')),
            >= '٠' and <= '٩' => (char)('0' + (ch - '٠')),
            _ => ch,
        }));
}

public class GetContactRequestByIdQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetContactRequestByIdQuery, ServiceResult<ContactRequestDto>>
{
    public async Task<ServiceResult<ContactRequestDto>> Handle(GetContactRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var entity = await db.ContactRequests.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        return entity is null
            ? ServiceResult<ContactRequestDto>.NotFound("Contact request not found.")
            : ServiceResult<ContactRequestDto>.Ok(SiteContentMap.ToDto(entity));
    }
}

public class GetCurrentAnnouncementBarQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetCurrentAnnouncementBarQuery, ServiceResult<AnnouncementBarDto>>
{
    public async Task<ServiceResult<AnnouncementBarDto>> Handle(GetCurrentAnnouncementBarQuery request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var bar = await db.AnnouncementBars
            .Where(b => b.IsActive
                        && (b.StartsAt == null || b.StartsAt <= now)
                        && (b.EndsAt == null || b.EndsAt >= now))
            .OrderBy(b => b.DisplayOrder)
            .ThenByDescending(b => b.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // Success with no data: "nothing to show right now" is not an error.
        return ServiceResult<AnnouncementBarDto>.Ok(bar is null ? null! : SiteContentMap.ToDto(bar));
    }
}

public class GetAnnouncementBarsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetAnnouncementBarsQuery, ServiceResult<AnnouncementBarListDto>>
{
    public async Task<ServiceResult<AnnouncementBarListDto>> Handle(GetAnnouncementBarsQuery request, CancellationToken cancellationToken)
    {
        var (page, size) = SiteContentMap.Paging(request.Page, request.PageSize);
        IQueryable<AnnouncementBar> query = db.AnnouncementBars;

        if (request.OnlyActives == true)
            query = query.Where(b => b.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var q = request.Q.Trim();
            query = query.Where(b => b.MessageFa.Contains(q) || b.MessageEn.Contains(q));
        }

        var total = await query.CountAsync(cancellationToken);
        page = Math.Min(page, total == 0 ? 1 : (total - 1) / size + 1);
        var highestOrder = await db.AnnouncementBars.MaxAsync(b => (int?)b.DisplayOrder, cancellationToken);
        var nextOrder = highestOrder is null ? 0 : highestOrder.Value == int.MaxValue ? int.MaxValue : highestOrder.Value + 1;
        var rows = await query
            .OrderByDescending(b => b.CreatedAt)
            .ThenByDescending(b => b.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return ServiceResult<AnnouncementBarListDto>.Ok(
            new AnnouncementBarListDto(rows.Select(SiteContentMap.ToDto).ToList(), total, page, size, nextOrder));
    }
}

public class GetAnnouncementBarByIdQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetAnnouncementBarByIdQuery, ServiceResult<AnnouncementBarDto>>
{
    public async Task<ServiceResult<AnnouncementBarDto>> Handle(GetAnnouncementBarByIdQuery request, CancellationToken cancellationToken)
    {
        var bar = await db.AnnouncementBars.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);
        return bar is null
            ? ServiceResult<AnnouncementBarDto>.NotFound("Announcement bar not found.")
            : ServiceResult<AnnouncementBarDto>.Ok(SiteContentMap.ToDto(bar));
    }
}

public class GetActiveThemeSettingQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetActiveThemeSettingQuery, ServiceResult<ThemeSettingDto>>
{
    public async Task<ServiceResult<ThemeSettingDto>> Handle(GetActiveThemeSettingQuery request, CancellationToken cancellationToken)
    {
        // Newest change wins if the one-active rule was ever bypassed.
        var theme = await db.ThemeSettings
            .Where(t => t.IsActive)
            .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return theme is null
            ? ServiceResult<ThemeSettingDto>.NotFound("No theme is active.")
            : ServiceResult<ThemeSettingDto>.Ok(SiteContentMap.ToDto(theme));
    }
}

public class GetThemeSettingsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetThemeSettingsQuery, ServiceResult<PagedListDto<ThemeSettingDto>>>
{
    public async Task<ServiceResult<PagedListDto<ThemeSettingDto>>> Handle(GetThemeSettingsQuery request, CancellationToken cancellationToken)
    {
        var (page, size) = SiteContentMap.Paging(request.Page, request.PageSize);
        IQueryable<ThemeSetting> query = db.ThemeSettings;

        if (request.OnlyActives == true)
            query = query.Where(t => t.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var q = request.Q.Trim();
            query = query.Where(t => t.Name.Contains(q));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return ServiceResult<PagedListDto<ThemeSettingDto>>.Ok(
            new PagedListDto<ThemeSettingDto>(rows.Select(SiteContentMap.ToDto).ToList(), total, page, size));
    }
}

public class GetThemeSettingByIdQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetThemeSettingByIdQuery, ServiceResult<ThemeSettingDto>>
{
    public async Task<ServiceResult<ThemeSettingDto>> Handle(GetThemeSettingByIdQuery request, CancellationToken cancellationToken)
    {
        var theme = await db.ThemeSettings.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        return theme is null
            ? ServiceResult<ThemeSettingDto>.NotFound("Theme not found.")
            : ServiceResult<ThemeSettingDto>.Ok(SiteContentMap.ToDto(theme));
    }
}

// ================= custom fonts =================

public class GetPublicCustomFontsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicCustomFontsQuery, ServiceResult<List<CustomFontDto>>>
{
    public async Task<ServiceResult<List<CustomFontDto>>> Handle(GetPublicCustomFontsQuery request, CancellationToken cancellationToken)
    {
        var rows = await db.CustomFonts
            .Where(f => f.IsActive && f.FileUrl != "")
            .OrderBy(f => f.Id)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<CustomFontDto>>.Ok(rows.Select(SiteContentMap.ToDto).ToList());
    }
}

public class GetCustomFontsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetCustomFontsQuery, ServiceResult<PagedListDto<CustomFontDto>>>
{
    public async Task<ServiceResult<PagedListDto<CustomFontDto>>> Handle(GetCustomFontsQuery request, CancellationToken cancellationToken)
    {
        var (page, size) = SiteContentMap.Paging(request.Page, request.PageSize);
        IQueryable<CustomFont> query = db.CustomFonts;
        if (request.OnlyActives == true)
            query = query.Where(f => f.IsActive);
        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var q = request.Q.Trim();
            query = query.Where(f => f.NameFa.Contains(q) || f.NameEn.Contains(q));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id).Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken);
        return ServiceResult<PagedListDto<CustomFontDto>>.Ok(
            new PagedListDto<CustomFontDto>(rows.Select(SiteContentMap.ToDto).ToList(), total, page, size));
    }
}

public class GetCustomFontByIdQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetCustomFontByIdQuery, ServiceResult<CustomFontDto>>
{
    public async Task<ServiceResult<CustomFontDto>> Handle(GetCustomFontByIdQuery request, CancellationToken cancellationToken)
    {
        var font = await db.CustomFonts.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        return font is null
            ? ServiceResult<CustomFontDto>.NotFound("Font not found.")
            : ServiceResult<CustomFontDto>.Ok(SiteContentMap.ToDto(font));
    }
}
