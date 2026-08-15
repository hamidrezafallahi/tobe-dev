using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>Audit row for invoice void (P062). Payments are never deleted.</summary>
public class InvoiceVoidChange : BaseEntity
{
    public const int ReasonMaxLength = 500;

    private InvoiceVoidChange() { }

    public int InvoiceId { get; private set; }
    public Invoice Invoice { get; private set; } = null!;
    public InvoiceStatus FromStatus { get; private set; }
    public string Reason { get; private set; } = "";
    public int? CreditNoteId { get; private set; }
    public CreditNote? CreditNote { get; private set; }
    public DateTime ChangedAt { get; private set; }

    public static InvoiceVoidChange Create(
        Invoice invoice,
        InvoiceStatus fromStatus,
        string reason,
        CreditNote? creditNote,
        int? currentUserId)
    {
        var note = reason.Trim();
        if (note.Length == 0)
            throw new DomainException("Void reason is required.");
        if (note.Length > ReasonMaxLength)
            throw new DomainException($"Void reason cannot exceed {ReasonMaxLength} characters.");

        var row = new InvoiceVoidChange
        {
            Invoice = invoice,
            InvoiceId = invoice.Id,
            FromStatus = fromStatus,
            Reason = note,
            CreditNote = creditNote,
            ChangedAt = DateTime.UtcNow
        };
        if (creditNote is { Id: > 0 })
            row.CreditNoteId = creditNote.Id;
        row.MarkCreated(currentUserId);
        return row;
    }
}
