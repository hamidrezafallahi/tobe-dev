using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Public site — a short strip above the header of every public page: Persian/English text, an optional link,
/// colours, height, an optional background image and a display window. <see cref="BaseEntity.IsActive"/> is the
/// show / hide switch. When several bars are visible at the same moment the lowest <see cref="DisplayOrder"/> wins.
/// </summary>
public class AnnouncementBar : BaseEntity
{
    public const int MinHeightPx = 24;
    public const int MaxHeightPx = 160;
    public const int DefaultHeightPx = 36;
    public const int MessageMaxLength = 300;
    public const int LinkUrlMaxLength = 500;
    public const int BackgroundImageUrlMaxLength = 300;
    public const string DefaultBackgroundColor = "#0b2340";
    public const string DefaultTextColor = "#ffffff";

    private AnnouncementBar() { }

    public string MessageFa { get; private set; } = string.Empty;
    public string MessageEn { get; private set; } = string.Empty;

    /// <summary>Click target: a site path such as /placement-request, or an absolute http(s) URL. Empty = no link.</summary>
    public string LinkUrl { get; private set; } = string.Empty;

    public string BackgroundImageUrl { get; private set; } = string.Empty;
    public string BackgroundColor { get; private set; } = DefaultBackgroundColor;
    public string TextColor { get; private set; } = DefaultTextColor;
    public int HeightPx { get; private set; } = DefaultHeightPx;

    /// <summary>Display window (UTC). Null means no bound on that side.</summary>
    public DateTime? StartsAt { get; private set; }
    public DateTime? EndsAt { get; private set; }

    /// <summary>When several bars are valid at once, the smaller number is shown.</summary>
    public int DisplayOrder { get; private set; }

    public static AnnouncementBar Create(
        string messageFa,
        string? messageEn,
        string? linkUrl,
        string? backgroundColor,
        string? textColor,
        int? heightPx,
        DateTime? startsAt,
        DateTime? endsAt,
        int? displayOrder,
        int? currentUserId)
    {
        var bar = new AnnouncementBar();
        bar.Apply(messageFa, messageEn, linkUrl, backgroundColor, textColor, heightPx, startsAt, endsAt, displayOrder);
        bar.MarkCreated(currentUserId);
        return bar;
    }

    /// <summary>Text, link and colours keep their value when null; the display window is always replaced (null clears it).</summary>
    public void Update(
        string? messageFa,
        string? messageEn,
        string? linkUrl,
        string? backgroundColor,
        string? textColor,
        int? heightPx,
        DateTime? startsAt,
        DateTime? endsAt,
        int? displayOrder,
        int currentUserId)
    {
        Apply(
            string.IsNullOrWhiteSpace(messageFa) ? MessageFa : messageFa,
            messageEn ?? MessageEn,
            linkUrl ?? LinkUrl,
            backgroundColor, textColor, heightPx, startsAt, endsAt, displayOrder);
        MarkUpdated(currentUserId);
    }

    public void SetBackgroundImage(string? url, int? currentUserId)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;
        var trimmed = url.Trim();
        if (trimmed.Length > BackgroundImageUrlMaxLength)
            throw new DomainException("The background image address is too long.");
        BackgroundImageUrl = trimmed;
        MarkUpdated(currentUserId);
    }

    public void ClearBackgroundImage(int? currentUserId)
    {
        BackgroundImageUrl = string.Empty;
        MarkUpdated(currentUserId);
    }

    /// <summary>Should this bar be on the site at <paramref name="utcNow"/>?</summary>
    public bool IsVisibleAt(DateTime utcNow) =>
        IsActive
        && !IsDeleted
        && (StartsAt is null || StartsAt <= utcNow)
        && (EndsAt is null || EndsAt >= utcNow);

    /// <summary>
    /// Accepts an empty value, a site path (with or without the leading slash), an absolute http(s) URL,
    /// or mailto:/tel:. Anything else (javascript:, data:, …) is refused.
    /// </summary>
    public static bool IsSafeLink(string? value)
    {
        var link = value?.Trim() ?? string.Empty;
        if (link.Length == 0)
            return true;
        if (link.StartsWith("//", StringComparison.Ordinal))
            return false;
        if (link.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || link.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(link, UriKind.Absolute, out _);
        if (link.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            || link.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            return true;
        // Any other "scheme:" prefix before the first slash is refused.
        var colon = link.IndexOf(':');
        var slash = link.IndexOf('/');
        return colon < 0 || (slash >= 0 && slash < colon);
    }

    private void Apply(
        string messageFa,
        string? messageEn,
        string? linkUrl,
        string? backgroundColor,
        string? textColor,
        int? heightPx,
        DateTime? startsAt,
        DateTime? endsAt,
        int? displayOrder)
    {
        if (string.IsNullOrWhiteSpace(messageFa))
            throw new DomainException("The Persian text of the bar is required.");
        if (messageFa.Trim().Length > MessageMaxLength || (messageEn?.Trim().Length ?? 0) > MessageMaxLength)
            throw new DomainException($"The bar text can be at most {MessageMaxLength} characters.");

        if (heightPx is { } h && (h < MinHeightPx || h > MaxHeightPx))
            throw new DomainException($"The bar height must be between {MinHeightPx} and {MaxHeightPx} pixels.");

        if (!string.IsNullOrWhiteSpace(backgroundColor) && !ThemeSetting.IsValidHex(backgroundColor))
            throw new DomainException("The background color must be a six-digit code like #0b2340.");
        if (!string.IsNullOrWhiteSpace(textColor) && !ThemeSetting.IsValidHex(textColor))
            throw new DomainException("The text color must be a six-digit code like #ffffff.");

        var link = (linkUrl ?? string.Empty).Trim();
        if (link.Length > LinkUrlMaxLength)
            throw new DomainException($"The link can be at most {LinkUrlMaxLength} characters.");
        if (!IsSafeLink(link))
            throw new DomainException("The link must be a site path such as /placement-request or a full http(s) address.");

        var start = ToUtc(startsAt);
        var end = ToUtc(endsAt);
        if (start is not null && end is not null && end < start)
            throw new DomainException("The end of the display period cannot be before its start.");

        MessageFa = messageFa.Trim();
        MessageEn = (messageEn ?? string.Empty).Trim();
        LinkUrl = link;
        if (!string.IsNullOrWhiteSpace(backgroundColor)) BackgroundColor = backgroundColor.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(textColor)) TextColor = textColor.Trim().ToLowerInvariant();
        if (heightPx.HasValue) HeightPx = heightPx.Value;
        StartsAt = start;
        EndsAt = end;
        if (displayOrder.HasValue) DisplayOrder = displayOrder.Value;
    }

    /// <summary>Local times are converted; unspecified ones are taken as UTC (the panel always sends UTC).</summary>
    private static DateTime? ToUtc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Utc } v => v,
        { Kind: DateTimeKind.Local } v => v.ToUniversalTime(),
        { } v => DateTime.SpecifyKind(v, DateTimeKind.Utc),
    };
}
