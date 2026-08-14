using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.8 — invoice issued from an enrollment (P054).</summary>
public class Invoice : BaseEntity
{
    public const int DefaultDueDays = 14;

    private readonly List<InvoiceLineItem> _lineItems = [];
    private readonly List<PaymentRecord> _payments = [];

    private Invoice() { }

    public int StudentUserId { get; private set; }
    public User Student { get; private set; } = null!;
    public int? EnrollmentId { get; private set; }
    public ClassEnrollment? Enrollment { get; private set; }
    public DateOnly IssueDate { get; private set; }
    public DateOnly DueDate { get; private set; }
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Draft;
    public decimal TotalAmount { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public string Currency { get; private set; } = FeePlan.DefaultCurrency;
    public IReadOnlyCollection<InvoiceLineItem> LineItems => _lineItems.AsReadOnly();
    public IReadOnlyCollection<PaymentRecord> Payments => _payments.AsReadOnly();
    public decimal NetAmount => TotalAmount - DiscountAmount;
    public decimal PaidAmount => _payments.Where(p => !p.IsDeleted).Sum(p => p.Amount);
    public decimal RemainingAmount => NetAmount - PaidAmount;

    public static Invoice IssueFromEnrollment(
        int enrollmentId,
        int studentUserId,
        string currency,
        DateOnly issueDate,
        DateOnly dueDate,
        IReadOnlyList<InvoiceLineDraft> lines,
        int? currentUserId = null)
    {
        if (enrollmentId <= 0)
            throw new DomainException("Enrollment is required.");
        if (studentUserId <= 0)
            throw new DomainException("Student is required.");
        if (lines is null || lines.Count == 0)
            throw new DomainException("Invoice needs at least one line item.");
        EnsureDates(issueDate, dueDate);

        var invoice = new Invoice
        {
            EnrollmentId = enrollmentId,
            StudentUserId = studentUserId,
            IssueDate = issueDate,
            DueDate = dueDate,
            Status = InvoiceStatus.Issued,
            Currency = FeePlan.NormalizeCurrency(currency),
            DiscountAmount = 0
        };
        foreach (var line in lines)
            invoice.AddLine(line.Description, line.UnitAmount, line.Quantity, line.FeePlanId, currentUserId);
        invoice.MarkCreated(currentUserId);
        return invoice;
    }

    private void AddLine(
        string description,
        decimal unitAmount,
        int quantity,
        int? feePlanId,
        int? currentUserId)
    {
        var item = InvoiceLineItem.Create(
            description,
            unitAmount,
            quantity,
            feePlanId,
            _lineItems.Count + 1,
            currentUserId);
        _lineItems.Add(item);
        Recalculate();
    }

    private void Recalculate()
    {
        TotalAmount = _lineItems.Where(l => !l.IsDeleted).Sum(l => l.LineTotal);
        EnsureDiscount();
    }

    private void EnsureDiscount()
    {
        if (DiscountAmount < 0)
            throw new DomainException("Discount cannot be negative.");
        if (DiscountAmount > TotalAmount)
            throw new DomainException("Discount cannot exceed total.");
    }

    public static void EnsureDates(DateOnly issueDate, DateOnly dueDate)
    {
        if (dueDate < issueDate)
            throw new DomainException("Due date cannot be before issue date.");
    }

    public static DateOnly DefaultDueDate(DateOnly issueDate) => issueDate.AddDays(DefaultDueDays);

    public PaymentRecord RecordManualPayment(
        decimal amount,
        PaymentMethod method,
        int receivedByUserId,
        string? referenceCode = null,
        DateTime? paidAt = null,
        int? currentUserId = null)
    {
        if (Status is InvoiceStatus.Draft or InvoiceStatus.Void)
            throw new DomainException("Cannot record payment on this invoice.");
        if (Status == InvoiceStatus.Paid)
            throw new DomainException("Invoice is already paid.");

        var payment = PaymentRecord.CreateManual(
            amount,
            method,
            receivedByUserId,
            referenceCode,
            paidAt ?? DateTime.UtcNow,
            currentUserId);
        if (PaidAmount + payment.Amount > NetAmount)
            throw new DomainException("Payment would exceed invoice net amount.");

        _payments.Add(payment);
        RefreshPaymentStatus();
        MarkUpdated(currentUserId);
        return payment;
    }

    /// <summary>DOMAIN §7.3 — Issued/PartiallyPaid past DueDate become Overdue. Paid/Void unchanged.</summary>
    public bool MarkOverdueIfPastDue(DateOnly today)
    {
        if (Status is not (InvoiceStatus.Issued or InvoiceStatus.PartiallyPaid))
            return false;
        if (today <= DueDate)
            return false;
        if (PaidAmount >= NetAmount)
            return false;

        Status = InvoiceStatus.Overdue;
        MarkUpdated(null);
        return true;
    }

    private void RefreshPaymentStatus()
    {
        var paid = PaidAmount;
        if (paid >= NetAmount)
        {
            Status = InvoiceStatus.Paid;
            return;
        }

        if (Status == InvoiceStatus.Overdue)
            return;

        Status = paid <= 0 ? InvoiceStatus.Issued : InvoiceStatus.PartiallyPaid;
    }
}

public readonly record struct InvoiceLineDraft(
    string Description,
    decimal UnitAmount,
    int Quantity = 1,
    int? FeePlanId = null);
