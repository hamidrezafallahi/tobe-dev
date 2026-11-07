using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Public site — one anonymous suggestion or criticism for the management (the «پیشنهادات و انتقادات» page).
/// Deliberately not a <see cref="BaseEntity"/>: the row must hold nothing that points back to the sender, so it has
/// no CreatedBy/UpdatedBy columns and no time of day that could be matched against a server log or a login.
/// Do not add a user, an IP address or a timestamp here.
/// </summary>
public class SiteFeedback
{
    public const int MessageMinLength = 3;
    public const int MessageMaxLength = 2000;

    /// <summary>Iran has a fixed offset (no daylight saving since 2022); the day the management reads is Iran's day.</summary>
    private static readonly TimeSpan IranOffset = TimeSpan.FromHours(3.5);

    private SiteFeedback() { }

    public int Id { get; private set; }

    public string Message { get; private set; } = string.Empty;

    /// <summary>The day only, in Iran time. Newest-first order comes from <see cref="Id"/>.</summary>
    public DateOnly SubmittedOn { get; private set; }

    public static SiteFeedback Create(string? message, DateTime utcNow)
    {
        var trimmed = message?.Trim() ?? string.Empty;
        if (trimmed.Length < MessageMinLength || trimmed.Length > MessageMaxLength)
            throw new DomainException($"Message must be between {MessageMinLength} and {MessageMaxLength} characters.");

        return new SiteFeedback
        {
            Message = trimmed,
            SubmittedOn = DateOnly.FromDateTime(utcNow + IranOffset),
        };
    }
}
