using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;

namespace LanguageInstitute.Application.Features.SiteContent;

internal static class SiteContentMap
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 200;

    public static (int Page, int Size) Paging(int? page, int? pageSize) =>
        (page is null or < 1 ? 1 : page.Value,
         pageSize is null or < 1 ? DefaultPageSize : Math.Min(pageSize.Value, MaxPageSize));

    /// <summary>Times are stored as UTC without a zone; mark them so JSON carries the Z and browsers convert correctly.</summary>
    public static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    public static DateTime? Utc(DateTime? value) => value is null ? null : Utc(value.Value);

    public static FaqDto ToDto(Faq f) => new(f.Id, f.IsActive, f.Question, f.Answer, f.DisplayOrder, f.UpdatedAt ?? f.CreatedAt);

    public static SiteFeedbackDto ToDto(SiteFeedback f) => new(f.Id, f.Message, f.SubmittedOn);

    public static ContactRequestDto ToDto(ContactRequest c) => new(
        c.Id, c.IsActive, c.FirstName, c.LastName, c.PhoneNumber, c.Email, c.Address,
        c.PreferredContactTime, c.Message, c.IsReviewed, c.AdminNote, Utc(c.CreatedAt), Utc(c.UpdatedAt));

    public static AnnouncementBarDto ToDto(AnnouncementBar b) => new(
        b.Id, b.IsActive, b.MessageFa, b.MessageEn, b.LinkUrl, b.BackgroundImageUrl, b.BackgroundColor,
        b.TextColor, b.HeightPx, Utc(b.StartsAt), Utc(b.EndsAt), b.DisplayOrder, Utc(b.CreatedAt), Utc(b.UpdatedAt));

    public static ThemeSettingDto ToDto(ThemeSetting t) => new(
        t.Id, t.IsActive, t.Name,
        t.PrimaryColor, t.SecondaryColor, t.HighlightColor, t.NeutralColor,
        t.SuccessColor, t.ErrorColor, t.WarningColor, t.InfoColor,
        t.SurfaceColor, t.SurfaceMutedColor, t.BorderColor, t.TextColor, t.TextMutedColor,
        t.FontFamily, t.HeadingFontFamily, t.BodyTextSize, t.BodyTextSizePx, t.HeadingTextSize, t.HeadingTextSizePx,
        t.BodyFontWeight, t.HeadingFontWeight,
        Utc(t.CreatedAt), Utc(t.UpdatedAt));

    public static CustomFontDto ToDto(CustomFont f) => new(
        f.Id, f.IsActive, f.Key, f.NameFa, f.NameEn, f.Category, f.FileUrl, Utc(f.CreatedAt), Utc(f.UpdatedAt));

    /// <summary>Folder of an announcement bar's background image under uploads/site.</summary>
    public static string AnnouncementFolder(int barId) => $"announcements/{barId}";
}
