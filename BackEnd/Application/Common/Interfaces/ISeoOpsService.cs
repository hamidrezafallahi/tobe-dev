using LanguageInstitute.Domain.Entities;

namespace LanguageInstitute.Application.Common.Interfaces;

public interface ISeoOpsService
{
    Task<IReadOnlyList<SeoSetting>> SettingsAsync(CancellationToken ct);
    Task<SeoSetting?> ResolveAsync(string path, CancellationToken ct);
    Task<SeoSetting> SaveAsync(SeoSetting setting, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
    Task<object?> ReportAsync(string kind, int take, int staleDays, int articleId, CancellationToken ct);
}
