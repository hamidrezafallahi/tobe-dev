using LanguageInstitute.Domain.Entities;

namespace LanguageInstitute.Application.Common.Interfaces;

public interface IAuditLogWriter
{
    Task WriteAsync(
        string action,
        string entityType,
        int entityId,
        int? actorUserId,
        object? before = null,
        object? after = null,
        CancellationToken cancellationToken = default);
}
