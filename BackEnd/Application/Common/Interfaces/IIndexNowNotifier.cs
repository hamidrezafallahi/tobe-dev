namespace LanguageInstitute.Application.Common.Interfaces;

public interface IIndexNowNotifier
{
    Task NotifyAsync(IEnumerable<string> relativePaths, CancellationToken cancellationToken = default);
}
