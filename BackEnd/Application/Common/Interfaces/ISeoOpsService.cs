using LanguageInstitute.Domain.Entities;

namespace LanguageInstitute.Application.Common.Interfaces;

public interface ISeoOpsService
{
    Task<IReadOnlyList<SeoSetting>> SettingsAsync(CancellationToken ct);
    Task<SeoSetting?> ResolveAsync(string path, CancellationToken ct);
    Task<SeoSetting> SaveAsync(SeoSetting setting, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
    Task<IndexNowHistoryPage> IndexNowHistoryAsync(int page, int pageSize, CancellationToken ct);
    Task<object?> ReportAsync(string kind, int take, int staleDays, int articleId, CancellationToken ct);
}

public record IndexNowHistoryPage(int Page, int PageSize, int Total, IReadOnlyList<IndexNowHistoryRow> Items);
public record IndexNowHistoryRow(Guid Id, string[] Paths, IReadOnlyList<string> TargetUrls, string[]? SubmittedUrls,
    DateTime CreatedAtUtc, DateTime AvailableAtUtc, DateTime? LastAttemptAtUtc, DateTime? CompletedAtUtc,
    Guid? LeaseId, int Attempts, string? ErrorCode, int? LastHttpStatus, string Status);
