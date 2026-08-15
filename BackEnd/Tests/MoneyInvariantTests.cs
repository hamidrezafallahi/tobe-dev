using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P067 — DOMAIN §8 Money invariants INV-40..42 (unit, no API).</summary>
public class MoneyInvariantTests
{
    [Fact]
    public void INV_40_Payment_amount_must_be_greater_than_zero()
    {
        var invoice = Issued(100m);

        Assert.Throws<DomainException>(() =>
            invoice.RecordManualPayment(0m, PaymentMethod.Cash, receivedByUserId: 2));
        Assert.Throws<DomainException>(() =>
            invoice.RecordManualPayment(-1m, PaymentMethod.Cash, receivedByUserId: 2));
        Assert.Empty(invoice.Payments);
        Assert.Equal(InvoiceStatus.Issued, invoice.Status);
    }

    [Fact]
    public void INV_41_Sum_of_payments_cannot_exceed_net()
    {
        var invoice = Issued(100m);
        invoice.RecordManualPayment(60m, PaymentMethod.Cash, 2);

        Assert.Throws<DomainException>(() =>
            invoice.RecordManualPayment(41m, PaymentMethod.Card, 2));
        Assert.Equal(60m, invoice.PaidAmount);
        Assert.Single(invoice.Payments);

        invoice.RecordManualPayment(40m, PaymentMethod.Transfer, 2);
        Assert.Equal(100m, invoice.PaidAmount);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(0m, invoice.RemainingAmount);
    }

    [Fact]
    public void INV_41_Net_after_discount_is_the_overpay_ceiling()
    {
        var invoice = Issued(100m);
        invoice.ApplyDiscount(30m, "INV-41");
        Assert.Equal(70m, invoice.NetAmount);

        Assert.Throws<DomainException>(() =>
            invoice.RecordManualPayment(71m, PaymentMethod.Cash, 2));

        invoice.RecordManualPayment(70m, PaymentMethod.Cash, 2);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(70m, invoice.PaidAmount);
    }

    [Fact]
    public void INV_42_Void_without_payments_needs_no_credit_note()
    {
        var invoice = Issued(250m);
        var audit = invoice.Void("Wrong student", currentUserId: 3);

        Assert.Equal(InvoiceStatus.Void, invoice.Status);
        Assert.Empty(invoice.Payments);
        Assert.Empty(invoice.CreditNotes);
        Assert.Null(audit.CreditNote);
        Assert.Equal("Wrong student", audit.Reason);
    }

    [Fact]
    public void INV_42_Void_with_payments_keeps_history_and_adds_credit_note()
    {
        var invoice = Issued(1_000m);
        invoice.RecordManualPayment(300m, PaymentMethod.Cash, 2);
        invoice.RecordManualPayment(100m, PaymentMethod.Card, 2);

        var audit = invoice.Void("Dropped", currentUserId: 8);

        Assert.Equal(InvoiceStatus.Void, invoice.Status);
        Assert.Equal(2, invoice.Payments.Count);
        Assert.Equal(400m, invoice.PaidAmount);
        var note = Assert.Single(invoice.CreditNotes);
        Assert.Equal(400m, note.Amount);
        Assert.Equal(note, audit.CreditNote);
        Assert.Equal("Dropped", note.Reason);
    }

    private static Invoice Issued(decimal amount)
    {
        var issue = new DateOnly(2026, 8, 15);
        return Invoice.IssueFromEnrollment(
            1, 1, "IRR", issue, issue, [new InvoiceLineDraft("Fee", amount)]);
    }
}
