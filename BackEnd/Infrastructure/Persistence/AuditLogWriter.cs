using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Persistence;

public class AuditLogWriter(IUnitOfWork db, ILogger<AuditLogWriter> logger) : IAuditLogWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public async Task WriteAsync(
        string action,
        string entityType,
        int entityId,
        int? actorUserId,
        object? before = null,
        object? after = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var row = AuditLog.Create(
                action,
                entityType,
                entityId,
                actorUserId,
                before is null ? null : JsonSerializer.Serialize(before, JsonOptions),
                after is null ? null : JsonSerializer.Serialize(after, JsonOptions));
            await db.AuditLogs.AddAsync(row, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // Audit must not break the primary business transaction after it already committed.
            logger.LogError(
                ex,
                "AuditLog write failed Action={Action} EntityType={EntityType} EntityId={EntityId}",
                action, entityType, entityId);
        }
    }
}
