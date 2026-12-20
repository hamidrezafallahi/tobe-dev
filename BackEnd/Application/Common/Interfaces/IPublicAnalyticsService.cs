namespace LanguageInstitute.Application.Common.Interfaces;

public interface IPublicAnalyticsService
{
    Task RecordAsync(string pageKind, string eventName, CancellationToken ct);
    Task<object> SummaryAsync(int days, CancellationToken ct);
}
