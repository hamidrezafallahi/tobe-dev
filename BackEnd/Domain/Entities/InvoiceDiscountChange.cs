using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>Minimal audit row for invoice discount changes (P061).</summary>
public class InvoiceDiscountChange : BaseEntity
{
    public const int ReasonMaxLength = 500;

    private InvoiceDiscountChange() { }

    public int InvoiceId { get; private set; }
    public Invoice Invoice { get; private set; } = null!;
    public decimal FromAmount { get; private set; }
    public decimal ToAmount { get; private set; }
    public string? Reason { get; private set; }
    public DateTime ChangedAt { get; private set; }

    public static InvoiceDiscountChange Create(
        Invoice invoice,
        decimal fromAmount,
        decimal toAmount,
        string? reason,
        int? currentUserId)
    {
        var note = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (note is { Length: > ReasonMaxLength })
            throw new DomainException($"Discount reason cannot exceed {ReasonMaxLength} characters.");

        var row = new InvoiceDiscountChange
        {
            Invoice = invoice,
            InvoiceId = invoice.Id,
            FromAmount = fromAmount,
            ToAmount = toAmount,
            Reason = note,
            ChangedAt = DateTime.UtcNow
        };
        row.MarkCreated(currentUserId);
        return row;
    }
}
