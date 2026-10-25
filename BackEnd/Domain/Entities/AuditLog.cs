using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>P085 / DOMAIN §4.9 — cross-cutting audit trail for sensitive ops.</summary>
public class AuditLog : BaseEntity
{
    public const int ActionMaxLength = 80;
    public const int EntityTypeMaxLength = 80;

    private AuditLog() { }

    public int? ActorUserId { get; private set; }
    public User? Actor { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public int EntityId { get; private set; }
    public string? BeforeJson { get; private set; }
    public string? AfterJson { get; private set; }
    public DateTime At { get; private set; }

    public static AuditLog Create(
        string action,
        string entityType,
        int entityId,
        int? actorUserId,
        string? beforeJson = null,
        string? afterJson = null)
    {
        if (string.IsNullOrWhiteSpace(action))
            throw new DomainException("Audit action is required.");
        if (string.IsNullOrWhiteSpace(entityType))
            throw new DomainException("Audit entity type is required.");
        if (entityId <= 0)
            throw new DomainException("Audit entity id is required.");

        var actionValue = action.Trim();
        var entityTypeValue = entityType.Trim();
        if (actionValue.Length > ActionMaxLength)
            throw new DomainException($"Audit action exceeds {ActionMaxLength} characters.");
        if (entityTypeValue.Length > EntityTypeMaxLength)
            throw new DomainException($"Audit entity type exceeds {EntityTypeMaxLength} characters.");

        var row = new AuditLog
        {
            ActorUserId = actorUserId is > 0 ? actorUserId : null,
            Action = actionValue,
            EntityType = entityTypeValue,
            EntityId = entityId,
            BeforeJson = NormalizeJson(beforeJson),
            AfterJson = NormalizeJson(afterJson),
            At = DateTime.UtcNow
        };
        row.MarkCreated(actorUserId);
        return row;
    }

    private static string? NormalizeJson(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public static class AuditActions
{
    public const string EnrollmentCreated = "EnrollmentCreated";
    public const string PaymentRecorded = "PaymentRecorded";
    public const string RoleChanged = "RoleChanged";
    public const string GradeChanged = "GradeChanged";
    public const string SessionKick = "SessionKick";
    public const string CertificateIssue = "CertificateIssue";
    public const string ThemeActivated = "ThemeActivated";
    public const string BackupRestored = "BackupRestored";
    public const string BackupDeleted = "BackupDeleted";
}

public static class AuditEntityTypes
{
    public const string ClassEnrollment = "ClassEnrollment";
    public const string Invoice = "Invoice";
    public const string User = "User";
    public const string AssignmentSubmission = "AssignmentSubmission";
    public const string LiveSession = "LiveSession";
    public const string Certificate = "Certificate";
    public const string ThemeSetting = "ThemeSetting";
    public const string Backup = "Backup";
}
