namespace LanguageInstitute.Domain.Entities;

/// <summary>Daily counters only; no visitor, student, IP, query, referrer, or event rows.</summary>
public sealed class PublicAnalyticsCounter
{
    public DateOnly Day { get; set; }
    public string PageKind { get; set; } = "";
    public string Event { get; set; } = "";
    public long Count { get; set; }
}
