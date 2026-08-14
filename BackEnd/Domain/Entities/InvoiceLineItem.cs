using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.8 LineItems — snapshot of tuition at issue time (P054).</summary>
public class InvoiceLineItem : BaseEntity
{
    public const int DescriptionMaxLength = 200;

    private InvoiceLineItem() { }

    public int InvoiceId { get; private set; }
    public Invoice Invoice { get; private set; } = null!;
    public string Description { get; private set; } = string.Empty;
    public int Quantity { get; private set; } = 1;
    public decimal UnitAmount { get; private set; }
    public decimal LineTotal { get; private set; }
    public int SortOrder { get; private set; }
    public int? FeePlanId { get; private set; }

    internal static InvoiceLineItem Create(
        string description,
        decimal unitAmount,
        int quantity,
        int? feePlanId,
        int sortOrder,
        int? currentUserId)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("Line description is required.");
        var trimmed = description.Trim();
        if (trimmed.Length > DescriptionMaxLength)
            throw new DomainException($"Line description cannot exceed {DescriptionMaxLength} characters.");
        if (quantity < 1)
            throw new DomainException("Quantity must be at least 1.");
        if (unitAmount < 0)
            throw new DomainException("Unit amount cannot be negative.");

        var item = new InvoiceLineItem
        {
            Description = trimmed,
            Quantity = quantity,
            UnitAmount = decimal.Round(unitAmount, 2, MidpointRounding.AwayFromZero),
            FeePlanId = feePlanId is > 0 ? feePlanId : null,
            SortOrder = sortOrder < 1 ? 1 : sortOrder
        };
        item.LineTotal = decimal.Round(item.UnitAmount * item.Quantity, 2, MidpointRounding.AwayFromZero);
        item.MarkCreated(currentUserId);
        return item;
    }
}
