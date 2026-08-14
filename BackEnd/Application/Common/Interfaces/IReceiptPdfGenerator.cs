namespace LanguageInstitute.Application.Common.Interfaces;

public record PaymentReceiptModel(
    int PaymentId,
    int InvoiceId,
    string StudentName,
    string StudentEmail,
    string? ClassTitle,
    decimal Amount,
    string Currency,
    string Method,
    string? ReferenceCode,
    DateTime PaidAt,
    string ReceivedByName,
    decimal InvoiceNet,
    decimal InvoicePaid,
    decimal InvoiceRemaining);

public interface IReceiptPdfGenerator
{
    byte[] Generate(PaymentReceiptModel model);
}
