using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.SiteContent;

// ================= Anonymous feedback =================

public class CreateSiteFeedbackCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<CreateSiteFeedbackCommand, ServiceResult<IdResultDto>>
{
    public async Task<ServiceResult<IdResultDto>> Handle(CreateSiteFeedbackCommand request, CancellationToken cancellationToken)
    {
        // The sender always gets the same answer: no row id to keep, and a bot cannot tell the honeypot caught it.
        var accepted = ServiceResult<IdResultDto>.Ok(new IdResultDto(0));
        if (!string.IsNullOrWhiteSpace(request.Website))
            return accepted;

        SiteFeedback entity;
        try
        {
            entity = SiteFeedback.Create(request.Message, DateTime.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<IdResultDto>.Failed(ex.Message);
        }

        db.SiteFeedback.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.FeedbackSubmittedAsync();
        return accepted;
    }
}

// ================= FAQ =================

public class CreateFaqCommandHandler(IUnitOfWork db) : IRequestHandler<CreateFaqCommand, ServiceResult<FaqDto>>
{
    public async Task<ServiceResult<FaqDto>> Handle(CreateFaqCommand request, CancellationToken cancellationToken)
    {
        var order = request.DisplayOrder
            ?? (await db.Faqs.MaxAsync(f => (int?)f.DisplayOrder, cancellationToken) ?? 0) + 1;

        Faq faq;
        try
        {
            faq = Faq.Create(request.Question, request.Answer, order, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<FaqDto>.Failed(ex.Message);
        }

        if (request.IsActive == false)
            faq.SetActive(false, request.CurrentUserId);

        db.Faqs.Add(faq);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<FaqDto>.Ok(SiteContentMap.ToDto(faq));
    }
}

public class UpdateFaqCommandHandler(IUnitOfWork db) : IRequestHandler<UpdateFaqCommand, ServiceResult<FaqDto>>
{
    public async Task<ServiceResult<FaqDto>> Handle(UpdateFaqCommand request, CancellationToken cancellationToken)
    {
        var faq = await db.Faqs.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (faq is null)
            return ServiceResult<FaqDto>.NotFound("FAQ not found.");

        try
        {
            faq.Update(request.Question, request.Answer, request.DisplayOrder, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<FaqDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<FaqDto>.Ok(SiteContentMap.ToDto(faq));
    }
}

public class SetFaqActiveCommandHandler(IUnitOfWork db) : IRequestHandler<SetFaqActiveCommand, ServiceResult<FaqDto>>
{
    public async Task<ServiceResult<FaqDto>> Handle(SetFaqActiveCommand request, CancellationToken cancellationToken)
    {
        var faq = await db.Faqs.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (faq is null)
            return ServiceResult<FaqDto>.NotFound("FAQ not found.");

        faq.SetActive(request.IsActive, request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<FaqDto>.Ok(SiteContentMap.ToDto(faq));
    }
}

public class ReorderFaqsCommandHandler(IUnitOfWork db) : IRequestHandler<ReorderFaqsCommand, ServiceResult<List<FaqDto>>>
{
    public async Task<ServiceResult<List<FaqDto>>> Handle(ReorderFaqsCommand request, CancellationToken cancellationToken)
    {
        var ids = request.Ids ?? [];
        if (ids.Count == 0 || ids.Distinct().Count() != ids.Count)
            return ServiceResult<List<FaqDto>>.Failed("The FAQ order is not valid.");

        var all = await db.Faqs
            .OrderBy(f => f.DisplayOrder)
            .ThenBy(f => f.Id)
            .ToListAsync(cancellationToken);
        var byId = all.ToDictionary(f => f.Id);
        if (ids.Any(id => !byId.ContainsKey(id)))
            return ServiceResult<List<FaqDto>>.NotFound("One of the FAQs was not found.");

        // Listed questions take positions 1..n; any others keep their relative order after them.
        var ordered = ids.Select(id => byId[id]).Concat(all.Where(f => !ids.Contains(f.Id))).ToList();
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].MoveTo(i + 1, request.CurrentUserId);

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<List<FaqDto>>.Ok(ordered.Select(SiteContentMap.ToDto).ToList());
    }
}

public class DeleteFaqCommandHandler(IUnitOfWork db) : IRequestHandler<DeleteFaqCommand, ServiceResult<IdResultDto>>
{
    public async Task<ServiceResult<IdResultDto>> Handle(DeleteFaqCommand request, CancellationToken cancellationToken)
    {
        var faq = await db.Faqs.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (faq is null)
            return ServiceResult<IdResultDto>.NotFound("FAQ not found.");

        faq.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<IdResultDto>.Ok(new IdResultDto(faq.Id));
    }
}

// ================= contact requests =================

public class CreateContactRequestCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<CreateContactRequestCommand, ServiceResult<IdResultDto>>
{
    public async Task<ServiceResult<IdResultDto>> Handle(CreateContactRequestCommand request, CancellationToken cancellationToken)
    {
        // Honeypot: bots fill the hidden field. Answer "ok" without saving so they learn nothing.
        if (!string.IsNullOrWhiteSpace(request.Website))
            return ServiceResult<IdResultDto>.Ok(new IdResultDto(0));

        ContactRequest entity;
        try
        {
            entity = ContactRequest.Create(
                request.FirstName ?? string.Empty,
                request.LastName ?? string.Empty,
                LanguageInstitute.Application.Common.Identity.PublicContactPhone.Normalize(request.PhoneNumber),
                request.Email,
                request.Address,
                request.PreferredContactTime,
                request.Message,
                request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<IdResultDto>.Failed(ex.Message);
        }

        db.ContactRequests.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.ContactRequestedAsync(entity);
        return ServiceResult<IdResultDto>.Ok(new IdResultDto(entity.Id));
    }
}

public class UpdateContactRequestCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateContactRequestCommand, ServiceResult<ContactRequestDto>>
{
    public async Task<ServiceResult<ContactRequestDto>> Handle(UpdateContactRequestCommand request, CancellationToken cancellationToken)
    {
        var entity = await db.ContactRequests.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<ContactRequestDto>.NotFound("Contact request not found.");

        try
        {
            var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber == entity.PhoneNumber
                ? null : LanguageInstitute.Application.Common.Identity.PublicContactPhone.Normalize(request.PhoneNumber);
            entity.Update(
                request.FirstName, request.LastName, phone, request.Email, request.Address,
                request.PreferredContactTime, request.Message, request.CurrentUserId);
            if (request.IsReviewed.HasValue || request.AdminNote != null)
                entity.SetReview(request.IsReviewed ?? entity.IsReviewed, request.AdminNote, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ContactRequestDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ContactRequestDto>.Ok(SiteContentMap.ToDto(entity));
    }
}

public class DeleteContactRequestCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteContactRequestCommand, ServiceResult<IdResultDto>>
{
    public async Task<ServiceResult<IdResultDto>> Handle(DeleteContactRequestCommand request, CancellationToken cancellationToken)
    {
        var entity = await db.ContactRequests.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<IdResultDto>.NotFound("Contact request not found.");

        entity.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<IdResultDto>.Ok(new IdResultDto(entity.Id));
    }
}

// ================= announcement bar =================

public class CreateAnnouncementBarCommandHandler(IUnitOfWork db, ISiteMediaStore media)
    : IRequestHandler<CreateAnnouncementBarCommand, ServiceResult<AnnouncementBarDto>>
{
    public async Task<ServiceResult<AnnouncementBarDto>> Handle(CreateAnnouncementBarCommand request, CancellationToken cancellationToken)
    {
        AnnouncementBar bar;
        try
        {
            bar = AnnouncementBar.Create(
                request.MessageFa ?? string.Empty, request.MessageEn, request.LinkUrl,
                request.BackgroundColor, request.TextColor, request.HeightPx,
                request.StartsAt, request.EndsAt, request.DisplayOrder, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<AnnouncementBarDto>.Failed(ex.Message);
        }

        if (request.BackgroundImage is { } image)
        {
            var saved = await AnnouncementImage.SaveAsync(media, image, cancellationToken);
            if (saved.Error is not null)
                return ServiceResult<AnnouncementBarDto>.Failed(saved.Error);
            bar.SetBackgroundImage(saved.Path, request.CurrentUserId);
        }

        if (request.IsActive == false)
            bar.SetActive(false, request.CurrentUserId);

        db.AnnouncementBars.Add(bar);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<AnnouncementBarDto>.Ok(SiteContentMap.ToDto(bar));
    }
}

public class UpdateAnnouncementBarCommandHandler(IUnitOfWork db, ISiteMediaStore media)
    : IRequestHandler<UpdateAnnouncementBarCommand, ServiceResult<AnnouncementBarDto>>
{
    public async Task<ServiceResult<AnnouncementBarDto>> Handle(UpdateAnnouncementBarCommand request, CancellationToken cancellationToken)
    {
        var bar = await db.AnnouncementBars.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);
        if (bar is null)
            return ServiceResult<AnnouncementBarDto>.NotFound("Announcement bar not found.");

        try
        {
            bar.Update(
                request.MessageFa, request.MessageEn, request.LinkUrl,
                request.BackgroundColor, request.TextColor, request.HeightPx,
                request.StartsAt, request.EndsAt, request.DisplayOrder, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<AnnouncementBarDto>.Failed(ex.Message);
        }

        if (request.IsActive is bool active && active != bar.IsActive)
            bar.SetActive(active, request.CurrentUserId);

        var previousImage = bar.BackgroundImageUrl;
        if (request.BackgroundImage is { } image)
        {
            var saved = await AnnouncementImage.SaveAsync(media, image, cancellationToken);
            if (saved.Error is not null)
                return ServiceResult<AnnouncementBarDto>.Failed(saved.Error);
            bar.SetBackgroundImage(saved.Path, request.CurrentUserId);
        }
        else if (request.RemoveBackgroundImage && previousImage.Length > 0)
        {
            bar.ClearBackgroundImage(request.CurrentUserId);
        }

        await db.SaveChangesAsync(cancellationToken);

        // The old file goes only after the new state is saved.
        if (previousImage.Length > 0 && previousImage != bar.BackgroundImageUrl)
            await media.DeleteAsync(previousImage, cancellationToken);

        return ServiceResult<AnnouncementBarDto>.Ok(SiteContentMap.ToDto(bar));
    }
}

public class SetAnnouncementBarActiveCommandHandler(IUnitOfWork db)
    : IRequestHandler<SetAnnouncementBarActiveCommand, ServiceResult<AnnouncementBarDto>>
{
    public async Task<ServiceResult<AnnouncementBarDto>> Handle(SetAnnouncementBarActiveCommand request, CancellationToken cancellationToken)
    {
        var bar = await db.AnnouncementBars.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);
        if (bar is null)
            return ServiceResult<AnnouncementBarDto>.NotFound("Announcement bar not found.");

        bar.SetActive(request.IsActive, request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<AnnouncementBarDto>.Ok(SiteContentMap.ToDto(bar));
    }
}

public class DeleteAnnouncementBarCommandHandler(IUnitOfWork db, ISiteMediaStore media)
    : IRequestHandler<DeleteAnnouncementBarCommand, ServiceResult<IdResultDto>>
{
    public async Task<ServiceResult<IdResultDto>> Handle(DeleteAnnouncementBarCommand request, CancellationToken cancellationToken)
    {
        var bar = await db.AnnouncementBars.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);
        if (bar is null)
            return ServiceResult<IdResultDto>.NotFound("Announcement bar not found.");

        var image = bar.BackgroundImageUrl;
        bar.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        if (image.Length > 0)
            await media.DeleteAsync(image, cancellationToken);
        return ServiceResult<IdResultDto>.Ok(new IdResultDto(bar.Id));
    }
}

internal static class AnnouncementImage
{
    public const string Folder = "announcements";

    public static async Task<(string? Path, string? Error)> SaveAsync(
        ISiteMediaStore media,
        SiteImageUpload image,
        CancellationToken cancellationToken)
    {
        var error = SiteImageRules.Validate(image.FileName, image.Length);
        if (error is not null)
            return (null, error);
        try
        {
            return (await media.SaveImageAsync(Folder, image, cancellationToken), null);
        }
        catch (DomainException ex)
        {
            return (null, ex.Message);
        }
    }
}

// ================= theme =================

public class CreateThemeSettingCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateThemeSettingCommand, ServiceResult<ThemeSettingDto>>
{
    public async Task<ServiceResult<ThemeSettingDto>> Handle(CreateThemeSettingCommand request, CancellationToken cancellationToken)
    {
        var fonts = await ThemeFontLookup.LoadAsync(db, cancellationToken);
        ThemeSetting theme;
        try
        {
            theme = ThemeSetting.Create(request.Name ?? string.Empty, new ThemePalette(
                request.PrimaryColor, request.SecondaryColor, request.HighlightColor, request.NeutralColor,
                request.SuccessColor, request.ErrorColor, request.WarningColor, request.InfoColor,
                request.SurfaceColor, request.SurfaceMutedColor, request.BorderColor, request.TextColor,
                request.TextMutedColor), request.CurrentUserId,
                request.FontFamily, request.HeadingFontFamily,
                new ThemeTypography(request.BodyTextSize, request.BodyTextSizePx, request.HeadingTextSize, request.HeadingTextSizePx,
                    request.BodyFontWeight, request.HeadingFontWeight),
                ThemeFontLookup.IsActiveKey(fonts.Keys));
        }
        catch (DomainException ex)
        {
            return ServiceResult<ThemeSettingDto>.Failed(ex.Message);
        }

        // A new theme does not go live by itself; the director activates it when ready.
        theme.SetActive(false, request.CurrentUserId);
        db.ThemeSettings.Add(theme);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ThemeSettingDto>.Ok(SiteContentMap.ToDto(theme));
    }
}

public class UpdateThemeSettingCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateThemeSettingCommand, ServiceResult<ThemeSettingDto>>
{
    public async Task<ServiceResult<ThemeSettingDto>> Handle(UpdateThemeSettingCommand request, CancellationToken cancellationToken)
    {
        var theme = await db.ThemeSettings.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (theme is null)
            return ServiceResult<ThemeSettingDto>.NotFound("Theme not found.");

        var fonts = await ThemeFontLookup.LoadAsync(db, cancellationToken);
        try
        {
            theme.Update(request.Name, new ThemePalette(
                request.PrimaryColor, request.SecondaryColor, request.HighlightColor, request.NeutralColor,
                request.SuccessColor, request.ErrorColor, request.WarningColor, request.InfoColor,
                request.SurfaceColor, request.SurfaceMutedColor, request.BorderColor, request.TextColor,
                request.TextMutedColor), request.CurrentUserId,
                request.FontFamily, request.HeadingFontFamily,
                new ThemeTypography(request.BodyTextSize, request.BodyTextSizePx, request.HeadingTextSize, request.HeadingTextSizePx,
                    request.BodyFontWeight, request.HeadingFontWeight),
                ThemeFontLookup.IsActiveKey(fonts.Keys));
        }
        catch (DomainException ex)
        {
            return ServiceResult<ThemeSettingDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ThemeSettingDto>.Ok(SiteContentMap.ToDto(theme));
    }
}

public class SetThemeSettingActiveCommandHandler(IUnitOfWork db, IAuditLogWriter audit)
    : IRequestHandler<SetThemeSettingActiveCommand, ServiceResult<ThemeSettingDto>>
{
    public async Task<ServiceResult<ThemeSettingDto>> Handle(SetThemeSettingActiveCommand request, CancellationToken cancellationToken)
    {
        var theme = await db.ThemeSettings.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (theme is null)
            return ServiceResult<ThemeSettingDto>.NotFound("Theme not found.");

        var others = await db.ThemeSettings
            .Where(t => t.IsActive && t.Id != theme.Id)
            .ToListAsync(cancellationToken);

        if (request.IsActive)
        {
            // Exactly one live theme: everything else goes off.
            foreach (var other in others)
                other.SetActive(false, request.CurrentUserId);
            theme.SetActive(true, request.CurrentUserId);
        }
        else
        {
            if (others.Count == 0)
                return ServiceResult<ThemeSettingDto>.Conflict("At least one theme must stay active. Activate another theme first.");
            theme.SetActive(false, request.CurrentUserId);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (request.IsActive)
            await audit.WriteAsync(
                AuditActions.ThemeActivated, AuditEntityTypes.ThemeSetting, theme.Id, request.CurrentUserId,
                before: others.Count > 0 ? new { previous = others.Select(o => o.Name).ToList() } : null,
                after: new { name = theme.Name },
                cancellationToken);

        return ServiceResult<ThemeSettingDto>.Ok(SiteContentMap.ToDto(theme));
    }
}

public class DeleteThemeSettingCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteThemeSettingCommand, ServiceResult<IdResultDto>>
{
    public async Task<ServiceResult<IdResultDto>> Handle(DeleteThemeSettingCommand request, CancellationToken cancellationToken)
    {
        var theme = await db.ThemeSettings.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (theme is null)
            return ServiceResult<IdResultDto>.NotFound("Theme not found.");
        if (theme.IsActive)
            return ServiceResult<IdResultDto>.Conflict("The active theme cannot be deleted. Activate another theme first.");

        theme.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<IdResultDto>.Ok(new IdResultDto(theme.Id));
    }
}

/// <summary>The uploaded fonts a theme may use: "custom-{id}" keys of active, not deleted fonts.</summary>
internal sealed class ThemeFontLookup
{
    public HashSet<string> Keys { get; private init; } = [];

    public static async Task<ThemeFontLookup> LoadAsync(IUnitOfWork db, CancellationToken cancellationToken)
    {
        var ids = await db.CustomFonts.Where(f => f.IsActive).Select(f => f.Id).ToListAsync(cancellationToken);
        return new ThemeFontLookup { Keys = ids.Select(CustomFont.KeyFor).ToHashSet(StringComparer.Ordinal) };
    }

    public static Func<string, bool> IsActiveKey(HashSet<string> keys) => keys.Contains;
}

// ================= custom fonts =================

public class CreateCustomFontCommandHandler(IUnitOfWork db, ISiteMediaStore media)
    : IRequestHandler<CreateCustomFontCommand, ServiceResult<CustomFontDto>>
{
    public async Task<ServiceResult<CustomFontDto>> Handle(CreateCustomFontCommand request, CancellationToken cancellationToken)
    {
        if (request.FontFile is not { } file)
            return ServiceResult<CustomFontDto>.Failed("The font file is required.");
        var fileError = SiteFontRules.Validate(file.FileName, file.Length);
        if (fileError is not null)
            return ServiceResult<CustomFontDto>.Failed(fileError);

        CustomFont font;
        try
        {
            font = CustomFont.Create(request.NameFa, request.NameEn, request.Category, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CustomFontDto>.Failed(ex.Message);
        }

        // The file path contains the font id, so the row is saved first and the path is filled in afterwards.
        // The row stays inactive until its file is stored, so a half-created font is never published.
        font.SetActive(false, request.CurrentUserId);
        db.CustomFonts.Add(font);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var stored = await media.SaveFontAsync(font.Id, file, cancellationToken);
            font.SetFile(stored, request.CurrentUserId);
            font.SetActive(true, request.CurrentUserId);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DomainException ex)
        {
            font.Delete(request.CurrentUserId);
            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<CustomFontDto>.Failed(ex.Message);
        }

        return ServiceResult<CustomFontDto>.Ok(SiteContentMap.ToDto(font));
    }
}

public class UpdateCustomFontCommandHandler(IUnitOfWork db, ISiteMediaStore media)
    : IRequestHandler<UpdateCustomFontCommand, ServiceResult<CustomFontDto>>
{
    public async Task<ServiceResult<CustomFontDto>> Handle(UpdateCustomFontCommand request, CancellationToken cancellationToken)
    {
        var font = await db.CustomFonts.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (font is null)
            return ServiceResult<CustomFontDto>.NotFound("Font not found.");

        var previous = font.FileUrl;
        string? stored = null;
        try
        {
            font.Update(request.NameFa, request.NameEn, request.Category, request.CurrentUserId);
            if (request.FontFile is { } file)
            {
                var fileError = SiteFontRules.Validate(file.FileName, file.Length);
                if (fileError is not null)
                    return ServiceResult<CustomFontDto>.Failed(fileError);
                stored = await media.SaveFontAsync(font.Id, file, cancellationToken);
                font.SetFile(stored, request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            await media.DeleteAsync(stored, cancellationToken);
            return ServiceResult<CustomFontDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (stored is not null && previous.Length > 0 && previous != stored)
            await media.DeleteAsync(previous, cancellationToken);
        return ServiceResult<CustomFontDto>.Ok(SiteContentMap.ToDto(font));
    }
}

public class SetCustomFontActiveCommandHandler(IUnitOfWork db)
    : IRequestHandler<SetCustomFontActiveCommand, ServiceResult<CustomFontDto>>
{
    public async Task<ServiceResult<CustomFontDto>> Handle(SetCustomFontActiveCommand request, CancellationToken cancellationToken)
    {
        var font = await db.CustomFonts.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (font is null)
            return ServiceResult<CustomFontDto>.NotFound("Font not found.");

        if (!request.IsActive && await CustomFontUsage.IsUsedByActiveThemeAsync(db, font, cancellationToken))
            return ServiceResult<CustomFontDto>.Conflict("The active theme uses this font. Change the theme font first.");

        font.SetActive(request.IsActive, request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<CustomFontDto>.Ok(SiteContentMap.ToDto(font));
    }
}

public class DeleteCustomFontCommandHandler(IUnitOfWork db, ISiteMediaStore media)
    : IRequestHandler<DeleteCustomFontCommand, ServiceResult<IdResultDto>>
{
    public async Task<ServiceResult<IdResultDto>> Handle(DeleteCustomFontCommand request, CancellationToken cancellationToken)
    {
        var font = await db.CustomFonts.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (font is null)
            return ServiceResult<IdResultDto>.NotFound("Font not found.");
        if (await CustomFontUsage.IsUsedByActiveThemeAsync(db, font, cancellationToken))
            return ServiceResult<IdResultDto>.Conflict("The active theme uses this font. Change the theme font first.");

        var file = font.FileUrl;
        font.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        await media.DeleteAsync(file, cancellationToken);
        return ServiceResult<IdResultDto>.Ok(new IdResultDto(font.Id));
    }
}

internal static class CustomFontUsage
{
    public static async Task<bool> IsUsedByActiveThemeAsync(IUnitOfWork db, CustomFont font, CancellationToken cancellationToken)
    {
        var key = font.Key;
        return await db.ThemeSettings.AnyAsync(
            t => t.IsActive && (t.FontFamily == key || t.HeadingFontFamily == key), cancellationToken);
    }
}
