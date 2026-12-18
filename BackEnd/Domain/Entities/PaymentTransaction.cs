using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>Provider-independent transaction lifecycle linked to the existing intent/invoice.</summary>
public class PaymentTransaction : BaseEntity
{
    public const int ReferenceMaxLength = 160;
    public const int StatusMaxLength = 40;
    public const int IdempotencyKeyMaxLength = 200;

    private PaymentTransaction() { }

    public int InvoiceId { get; private set; }
    public Invoice Invoice { get; private set; } = null!;
    public int OnlinePaymentIntentId { get; private set; }
    public OnlinePaymentIntent Intent { get; private set; } = null!;
    public string ProviderKey { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string? ProviderReference { get; private set; }
    public string Status { get; private set; } = "Started";
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = FeePlan.DefaultCurrency;
    public DateTime? SettledAt { get; private set; }
    public DateTime? FailedAt { get; private set; }
    public string? LastError { get; private set; }

    public static PaymentTransaction Start(
        int invoiceId,
        int intentId,
        string providerKey,
        string idempotencyKey,
        decimal amount,
        string currency,
        int? currentUserId = null)
    {
        if (invoiceId <= 0 || intentId <= 0) throw new DomainException("Payment intent is invalid.");
        if (string.IsNullOrWhiteSpace(providerKey)) throw new DomainException("Payment provider is required.");
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > IdempotencyKeyMaxLength)
            throw new DomainException("Payment idempotency key is invalid.");
        if (amount <= 0) throw new DomainException("Payment amount must be positive.");
        var transaction = new PaymentTransaction
        {
            InvoiceId = invoiceId,
            OnlinePaymentIntentId = intentId,
            ProviderKey = providerKey.Trim().ToLowerInvariant(),
            IdempotencyKey = idempotencyKey.Trim(),
            Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero),
            Currency = FeePlan.NormalizeCurrency(currency),
            Status = "Started"
        };
        transaction.MarkCreated(currentUserId);
        return transaction;
    }

    public void MarkInitiated(string providerReference, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(providerReference) || providerReference.Length > ReferenceMaxLength)
            throw new DomainException("Provider reference is invalid.");
        if (Status is "Settled" or "Failed") return;
        ProviderReference = providerReference.Trim();
        Status = "AwaitingVerification";
        MarkUpdated(currentUserId);
    }

    public bool MarkSettled(string providerReference, int? currentUserId = null)
    {
        if (Status == "Settled") return false;
        ProviderReference = string.IsNullOrWhiteSpace(providerReference) ? ProviderReference : providerReference.Trim();
        Status = "Settled";
        SettledAt = DateTime.UtcNow;
        FailedAt = null;
        LastError = null;
        MarkUpdated(currentUserId);
        return true;
    }

    public void MarkFailed(string reason, int? currentUserId = null)
    {
        if (Status == "Settled") return;
        Status = "Failed";
        FailedAt = DateTime.UtcNow;
        LastError = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        MarkUpdated(currentUserId);
    }
}
