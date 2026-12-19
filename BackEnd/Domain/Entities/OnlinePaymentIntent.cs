using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>P064 — local sandbox payment intent (no real PSP). History kept; never hard-deleted.</summary>
public class OnlinePaymentIntent : BaseEntity
{
    public const int AuthorityMaxLength = 64;
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(30);

    private OnlinePaymentIntent() { }

    public string Authority { get; private set; } = "";
    public int InvoiceId { get; private set; }
    public Invoice Invoice { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public OnlinePaymentIntentStatus Status { get; private set; } = OnlinePaymentIntentStatus.Pending;
    public DateTime ExpiresAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public static OnlinePaymentIntent Start(
        Invoice invoice,
        decimal amount,
        int? currentUserId = null,
        TimeSpan? ttl = null)
    {
        if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Void or InvoiceStatus.Paid)
            throw new DomainException("Cannot start online payment for this invoice.");
        if (amount <= 0)
            throw new DomainException("Payment amount must be greater than zero.");

        var rounded = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded > invoice.RemainingAmount)
            throw new DomainException("Payment would exceed invoice net amount.");

        var row = new OnlinePaymentIntent
        {
            Invoice = invoice,
            InvoiceId = invoice.Id,
            Authority = "SBX" + Guid.NewGuid().ToString("N"),
            Amount = rounded,
            Status = OnlinePaymentIntentStatus.Pending,
            ExpiresAt = DateTime.UtcNow.Add(ttl ?? DefaultTtl)
        };
        row.MarkCreated(currentUserId);
        return row;
    }

    public void EnsurePayable()
    {
        if (Status != OnlinePaymentIntentStatus.Pending)
            throw new DomainException("Online payment intent is not pending.");
        if (DateTime.UtcNow > ExpiresAt)
        {
            Status = OnlinePaymentIntentStatus.Expired;
            MarkUpdated(null);
            throw new DomainException("Online payment intent has expired.");
        }
    }

    public void MarkPaid(int? currentUserId = null)
    {
        EnsurePayable();
        Status = OnlinePaymentIntentStatus.Paid;
        CompletedAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }

    public void MarkProviderVerifiedPaid(int? currentUserId = null)
    {
        if (Status != OnlinePaymentIntentStatus.Pending)
            throw new DomainException("Only pending intents can settle.");
        Status = OnlinePaymentIntentStatus.Paid;
        CompletedAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }

    public void MarkFailed(int? currentUserId = null)
    {
        EnsurePayable();
        Status = OnlinePaymentIntentStatus.Failed;
        CompletedAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }
}
