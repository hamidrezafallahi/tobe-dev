namespace LanguageInstitute.Application.Common.Interfaces;

/// <summary>Serialize management writes before reading actor/target state. Dispose rolls back unless committed.</summary>
public interface IUserManagementWriteScope
{
    Task<IUserManagementTransaction> BeginAsync(CancellationToken cancellationToken);
}

public interface IUserManagementTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
