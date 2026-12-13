namespace LanguageInstitute.Application.Capabilities.StudioArticles;

public interface IStudioArticleWriteScope
{
    Task<IStudioArticleTransaction> BeginAsync(CancellationToken ct);
}
public interface IStudioArticleTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
}
