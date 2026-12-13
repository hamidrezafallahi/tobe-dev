namespace LanguageInstitute.Application.Common.Interfaces;

/// <summary>Serialize class plan, weekly schedule and occurrence writes before reading their shared state.</summary>
public interface IClassPlanningWriteScope
{
    Task<IClassPlanningTransaction> BeginAsync(CancellationToken cancellationToken);
}
public interface IClassPlanningTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
