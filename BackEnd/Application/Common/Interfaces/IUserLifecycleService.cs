using Common;

namespace LanguageInstitute.Application.Common.Interfaces;

public sealed record ManagedUser(int Id,string Email,string FullName,string? Phone,string Role,bool IsActive,bool IsDeleted,DateTime? DeletedAt);
public sealed record ManagedUserPage(IReadOnlyList<ManagedUser> Items,int Total,int Page,int Take);

public interface IUserLifecycleService
{
    Task<ServiceResult<ManagedUserPage>> ListAsync(int? actorId,string state,int page,int take,CancellationToken ct);
    Task<ServiceResult<object>> SetActiveAsync(int? actorId,int targetId,bool active,CancellationToken ct);
    Task<ServiceResult<object>> RestoreAsync(int? actorId,int targetId,CancellationToken ct);
    Task<ServiceResult<object>> HardDeleteAsync(int? actorId,int targetId,bool confirmed,string currentPassword,CancellationToken ct);
}
