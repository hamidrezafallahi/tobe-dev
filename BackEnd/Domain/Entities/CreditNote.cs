using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.8 / INV-42 — compensating document when voiding an invoice that has payments (P062).</summary>
public class CreditNote : BaseEntity
{
    public const int ReasonMaxLength = 500;

    private CreditNote() { }

    public int InvoiceId { get; private set; }
    public Invoice Invoice { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public string Reason { get; private set; } = "";
    public DateTime IssuedAt { get; private set; }

    internal static CreditNote Create(
        Invoice invoice,
        decimal amount,
        string reason,
        int? currentUserId)
    {
        if (amount <= 0)
            throw new DomainException("Credit note amount must be greater than zero.");

        var note = reason.Trim();
        if (note.Length == 0)
            throw new DomainException("Credit note reason is required.");
        if (note.Length > ReasonMaxLength)
            throw new DomainException($"Credit note reason cannot exceed {ReasonMaxLength} characters.");

        var row = new CreditNote
        {
            Invoice = invoice,
            InvoiceId = invoice.Id,
            Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero),
            Reason = note,
            IssuedAt = DateTime.UtcNow
        };
        row.MarkCreated(currentUserId);
        return row;
    }
}
