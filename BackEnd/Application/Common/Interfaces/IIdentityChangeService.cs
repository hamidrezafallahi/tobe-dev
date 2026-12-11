using Common;
using LanguageInstitute.Application.Common.Identity;

namespace LanguageInstitute.Application.Common.Interfaces;

public interface IIdentityReservationStore
{
    Task<IdentityConflict> PendingConflictAsync(string? email, string? phone, CancellationToken ct);
    Task<int?> VerifiedPhoneOwnerAsync(string phone, CancellationToken ct);
}

public interface IIdentityChangeService
{
    Task<ServiceResult<IdentityChangeTicket>> StartAsync(int? actorId, int targetId, string kind,
        string value, string actorPassword, CancellationToken ct);
    Task<ServiceResult<IdentityChangeTicket>> PendingAsync(int? targetId, CancellationToken ct);
    Task<ServiceResult<object>> ConfirmAsync(int? targetId, Guid requestId, string password,
        string oldCode, string newCode, CancellationToken ct);
}

public sealed record IdentityChangeTicket(Guid RequestId, DateTimeOffset ExpiresAt, string Kind);

/// <summary>Real delivery is required for both channels; false must never mark a challenge sent.</summary>
public interface IIdentityChallengeDelivery
{
    bool CanSend(string kind, string destination);
    Task<bool> SendAsync(string kind, string destination, string code, bool oldChannel, CancellationToken ct);
}
