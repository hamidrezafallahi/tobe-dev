using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public abstract class BaseEntity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public int Id { get; protected set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    public bool IsDeleted { get; private set; }
    public bool IsActive { get; private set; } = true;

    public int? CreatedBy { get; private set; }
    public int? UpdatedBy { get; private set; }
    public int? DeletedBy { get; private set; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void AddDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void MarkCreated(int? userId = null)
    {
        CreatedAt = DateTime.UtcNow;
        CreatedBy = userId;
        IsActive = true;
    }

    protected void MarkUpdated(int? userId = null)
    {
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = userId;
    }

    protected void MarkDeleted(int? userId = null)
    {
        if (IsDeleted)
            throw new DomainException("This item has already been deleted.");

        IsDeleted = true;
        DeletedAt = DateTime.UtcNow;
        DeletedBy = userId;
        AddDomainEvent(new EntityDeletedEvent(GetType().Name, Id));
    }

    protected void RestoreDeleted(int? userId = null)
    {
        if (!IsDeleted) throw new DomainException("This item is not deleted.");
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
        IsActive = false;
        MarkUpdated(userId);
    }

    public void SetActive(bool isActive, int? userId = null)
    {
        IsActive = isActive;
        MarkUpdated(userId);
    }

    public void Delete(int? currentUserId = null) => MarkDeleted(currentUserId);
}

public sealed record EntityDeletedEvent(string EntityType, int EntityId) : DomainEvent;
