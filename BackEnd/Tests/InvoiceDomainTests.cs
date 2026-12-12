using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Xunit;

namespace LanguageInstitute.Tests;

public class InvoiceDomainTests
{
    [Fact]
    public void P054_Issue_from_enrollment_sets_issued_totals()
    {
        var issue = new DateOnly(2026, 8, 14);
        var invoice = Invoice.IssueFromEnrollment(
            7,
            3,
            "irr",
            issue,
            Invoice.DefaultDueDate(issue),
            [new InvoiceLineDraft("B1 tuition", 1_500_000m)]);

        Assert.Equal(InvoiceStatus.Issued, invoice.Status);
        Assert.Equal(7, invoice.EnrollmentId);
        Assert.Equal(3, invoice.StudentUserId);
        Assert.Equal("IRR", invoice.Currency);
        Assert.Equal(1_500_000m, invoice.TotalAmount);
        Assert.Equal(0m, invoice.DiscountAmount);
        Assert.Equal(1_500_000m, invoice.NetAmount);
        Assert.Equal(new DateOnly(2026, 8, 28), invoice.DueDate);
        var line = Assert.Single(invoice.LineItems);
        Assert.Equal(1, line.Quantity);
        Assert.Equal(1_500_000m, line.LineTotal);
    }

    [Fact]
    public void Zero_tariff_is_settled_without_receipt_or_overdue_debt()
    {
        var date = new DateOnly(2026, 8, 14);
        var invoice = Invoice.IssueFromEnrollment(1, 1, "IRR", date, date,
            [new InvoiceLineDraft("Free tuition", 0m, FeePlanId: 7)]);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(0m, invoice.RemainingAmount);
        Assert.Equal(0m, invoice.PaidAmount);
        Assert.Empty(invoice.Payments);
        Assert.Equal(7, Assert.Single(invoice.LineItems).FeePlanId);
        Assert.False(invoice.MarkOverdueIfPastDue(date.AddDays(1)));
    }

    [Fact]
    public void P054_Due_before_issue_is_rejected()
    {
        var issue = new DateOnly(2026, 8, 14);
        Assert.Throws<DomainException>(() =>
            Invoice.IssueFromEnrollment(
                1,
                1,
                "IRR",
                issue,
                issue.AddDays(-1),
                [new InvoiceLineDraft("Fee", 10m)]));
    }

    [Fact]
    public void P054_Empty_lines_are_rejected()
    {
        var issue = new DateOnly(2026, 8, 14);
        Assert.Throws<DomainException>(() =>
            Invoice.IssueFromEnrollment(1, 1, "IRR", issue, issue, []));
    }

    [Fact]
    public void P054_Negative_unit_amount_is_rejected()
    {
        var issue = new DateOnly(2026, 8, 14);
        Assert.Throws<DomainException>(() =>
            Invoice.IssueFromEnrollment(
                1,
                1,
                "IRR",
                issue,
                issue,
                [new InvoiceLineDraft("Fee", -1m)]));
    }

    [Fact]
    public void P055_Full_cash_payment_marks_invoice_paid()
    {
        var invoice = Issued(1_000_000m);
        invoice.RecordManualPayment(1_000_000m, PaymentMethod.Cash, receivedByUserId: 2);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(1_000_000m, invoice.PaidAmount);
        Assert.Equal(0m, invoice.RemainingAmount);
        Assert.Equal(PaymentMethod.Cash, Assert.Single(invoice.Payments).Method);
    }

    [Fact]
    public void P055_Partial_then_remainder()
    {
        var invoice = Issued(1_000_000m);
        invoice.RecordManualPayment(400_000m, PaymentMethod.Card, 2);
        Assert.Equal(InvoiceStatus.PartiallyPaid, invoice.Status);
        invoice.RecordManualPayment(600_000m, PaymentMethod.Transfer, 2, "TR-9");
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(2, invoice.Payments.Count);
    }

    [Fact]
    public void P055_Overpay_and_zero_amount_are_rejected()
    {
        var invoice = Issued(100m);
        Assert.Throws<DomainException>(() =>
            invoice.RecordManualPayment(101m, PaymentMethod.Cash, 2));
        Assert.Throws<DomainException>(() =>
            invoice.RecordManualPayment(0m, PaymentMethod.Cash, 2));
        Assert.Throws<DomainException>(() =>
            invoice.RecordManualPayment(10m, PaymentMethod.OnlineGateway, 2));
    }

    [Fact]
    public void P056_Past_due_issued_becomes_overdue()
    {
        var issue = new DateOnly(2026, 8, 1);
        var due = new DateOnly(2026, 8, 10);
        var invoice = Invoice.IssueFromEnrollment(
            1, 1, "IRR", issue, due, [new InvoiceLineDraft("Fee", 100m)]);

        Assert.False(invoice.MarkOverdueIfPastDue(due));
        Assert.Equal(InvoiceStatus.Issued, invoice.Status);
        Assert.True(invoice.MarkOverdueIfPastDue(due.AddDays(1)));
        Assert.Equal(InvoiceStatus.Overdue, invoice.Status);
        Assert.False(invoice.MarkOverdueIfPastDue(due.AddDays(2)));
    }

    [Fact]
    public void P056_Paid_is_not_marked_overdue()
    {
        var invoice = Issued(100m);
        invoice.RecordManualPayment(100m, PaymentMethod.Cash, 2);
        Assert.False(invoice.MarkOverdueIfPastDue(invoice.DueDate.AddDays(30)));
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public void P056_Partial_past_due_stays_overdue_until_paid()
    {
        var issue = new DateOnly(2026, 8, 1);
        var due = new DateOnly(2026, 8, 10);
        var invoice = Invoice.IssueFromEnrollment(
            1, 1, "IRR", issue, due, [new InvoiceLineDraft("Fee", 100m)]);
        invoice.RecordManualPayment(40m, PaymentMethod.Card, 2);
        Assert.True(invoice.MarkOverdueIfPastDue(due.AddDays(1)));
        invoice.RecordManualPayment(20m, PaymentMethod.Cash, 2);
        Assert.Equal(InvoiceStatus.Overdue, invoice.Status);
        invoice.RecordManualPayment(40m, PaymentMethod.Transfer, 2);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public void P061_Apply_discount_updates_net_and_audits()
    {
        var invoice = Issued(1_000_000m);
        var change = invoice.ApplyDiscount(200_000m, "Sibling discount", currentUserId: 9);
        Assert.Equal(200_000m, invoice.DiscountAmount);
        Assert.Equal(800_000m, invoice.NetAmount);
        Assert.Equal(0m, change.FromAmount);
        Assert.Equal(200_000m, change.ToAmount);
        Assert.Equal("Sibling discount", change.Reason);
        Assert.Equal(9, change.CreatedBy);
        Assert.Single(invoice.DiscountChanges);
    }

    [Fact]
    public void P061_Discount_that_clears_remaining_marks_paid()
    {
        var invoice = Issued(100m);
        invoice.RecordManualPayment(70m, PaymentMethod.Cash, 2);
        invoice.ApplyDiscount(30m, "Loyalty");
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(0m, invoice.RemainingAmount);
    }

    [Fact]
    public void P061_Discount_below_paid_or_over_total_rejected()
    {
        var invoice = Issued(100m);
        invoice.RecordManualPayment(40m, PaymentMethod.Cash, 2);
        Assert.Throws<DomainException>(() => invoice.ApplyDiscount(70m));
        Assert.Throws<DomainException>(() => invoice.ApplyDiscount(101m));
        Assert.Throws<DomainException>(() => invoice.ApplyDiscount(-1m));
    }

    [Fact]
    public void P061_Discount_on_paid_invoice_rejected()
    {
        var invoice = Issued(100m);
        invoice.RecordManualPayment(100m, PaymentMethod.Cash, 2);
        Assert.Throws<DomainException>(() => invoice.ApplyDiscount(10m));
    }

    [Fact]
    public void P062_Void_unpaid_without_credit_note()
    {
        var invoice = Issued(100m);
        var audit = invoice.Void("Wrong fee plan", currentUserId: 5);
        Assert.Equal(InvoiceStatus.Void, invoice.Status);
        Assert.Equal(InvoiceStatus.Issued, audit.FromStatus);
        Assert.Equal("Wrong fee plan", audit.Reason);
        Assert.Null(audit.CreditNote);
        Assert.Empty(invoice.CreditNotes);
        Assert.Empty(invoice.Payments);
        Assert.Single(invoice.VoidChanges);
    }

    [Fact]
    public void P062_Void_with_payments_creates_credit_note_keeps_history()
    {
        var invoice = Issued(1_000_000m);
        invoice.RecordManualPayment(400_000m, PaymentMethod.Cash, 2);
        invoice.RecordManualPayment(200_000m, PaymentMethod.Card, 2);
        Assert.Equal(2, invoice.Payments.Count);

        var audit = invoice.Void("Student dropped", 7);
        Assert.Equal(InvoiceStatus.Void, invoice.Status);
        Assert.Equal(InvoiceStatus.PartiallyPaid, audit.FromStatus);
        Assert.Equal(2, invoice.Payments.Count);
        var note = Assert.Single(invoice.CreditNotes);
        Assert.Equal(600_000m, note.Amount);
        Assert.Equal("Student dropped", note.Reason);
        Assert.NotNull(audit.CreditNote);
        Assert.Equal(note, audit.CreditNote);
    }

    [Fact]
    public void P062_Void_requires_reason_and_rejects_double_void()
    {
        var invoice = Issued(50m);
        Assert.Throws<DomainException>(() => invoice.Void("  "));
        invoice.Void("First void");
        Assert.Throws<DomainException>(() => invoice.Void("Again"));
    }

    private static Invoice Issued(decimal amount)
    {
        var issue = new DateOnly(2026, 8, 14);
        return Invoice.IssueFromEnrollment(
            1, 1, "IRR", issue, issue, [new InvoiceLineDraft("Fee", amount)]);
    }
}
