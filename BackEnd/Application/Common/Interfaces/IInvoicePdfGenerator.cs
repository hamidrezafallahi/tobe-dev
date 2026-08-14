namespace LanguageInstitute.Application.Common.Interfaces;

public record InvoicePdfLineModel(
    string Description,
    int Quantity,
    decimal UnitAmount,
    decimal LineTotal);

public record InvoicePdfModel(
    int InvoiceId,
    string StudentName,
    string StudentEmail,
    string? ClassTitle,
    DateOnly IssueDate,
    DateOnly DueDate,
    string Status,
    string Currency,
    IReadOnlyList<InvoicePdfLineModel> Lines,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal PaidAmount,
    decimal RemainingAmount);

public interface IInvoicePdfGenerator
{
    byte[] Generate(InvoicePdfModel model);
}
