using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN WaitlistEntry — queue when class is at capacity (P019).</summary>
public class WaitlistEntry : BaseEntity
{
    public const int OfferTtlHours = 48;

    private WaitlistEntry() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public int StudentUserId { get; private set; }
    public User Student { get; private set; } = null!;
    public int Position { get; private set; }
    public WaitlistStatus Status { get; private set; } = WaitlistStatus.Waiting;
    public DateTime QueuedAt { get; private set; }
    public DateTime? OfferedAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public DateTime? AcceptedAt { get; private set; }

    public bool IsOpen => Status is WaitlistStatus.Waiting or WaitlistStatus.Offered;

    public static WaitlistEntry Join(int classId, int studentUserId, int position, int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (studentUserId <= 0)
            throw new DomainException("Student is required.");
        if (position < 1)
            throw new DomainException("Waitlist position is invalid.");

        var entry = new WaitlistEntry
        {
            ClassId = classId,
            StudentUserId = studentUserId,
            Position = position,
            Status = WaitlistStatus.Waiting,
            QueuedAt = DateTime.UtcNow
        };
        entry.MarkCreated(currentUserId);
        return entry;
    }

    public void Requeue(int position, int? currentUserId = null)
    {
        if (Status is not (WaitlistStatus.Expired or WaitlistStatus.Cancelled))
            throw new DomainException("Only expired or cancelled waitlist entries can rejoin.");
        Position = position;
        Status = WaitlistStatus.Waiting;
        QueuedAt = DateTime.UtcNow;
        OfferedAt = null;
        ExpiresAt = null;
        AcceptedAt = null;
        MarkUpdated(currentUserId);
    }

    public void Offer(DateTime expiresAtUtc, int? currentUserId = null)
    {
        if (Status != WaitlistStatus.Waiting)
            throw new DomainException("Only waiting entries can be offered a seat.");
        if (expiresAtUtc <= DateTime.UtcNow)
            throw new DomainException("Offer expiry must be in the future.");

        Status = WaitlistStatus.Offered;
        OfferedAt = DateTime.UtcNow;
        ExpiresAt = expiresAtUtc;
        MarkUpdated(currentUserId);
    }

    public void Accept(int? currentUserId = null)
    {
        if (Status != WaitlistStatus.Offered)
            throw new DomainException("Only offered entries can be accepted.");
        if (ExpiresAt is DateTime exp && exp <= DateTime.UtcNow)
            throw new DomainException("Waitlist offer has expired.");

        Status = WaitlistStatus.Accepted;
        AcceptedAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }

    public void Expire(int? currentUserId = null)
    {
        if (Status != WaitlistStatus.Offered)
            throw new DomainException("Only offered entries can expire.");

        Status = WaitlistStatus.Expired;
        MarkUpdated(currentUserId);
    }

    public void Cancel(int? currentUserId = null)
    {
        if (Status is WaitlistStatus.Accepted or WaitlistStatus.Cancelled)
            throw new DomainException("Waitlist entry cannot be cancelled.");

        Status = WaitlistStatus.Cancelled;
        MarkUpdated(currentUserId);
    }
}
