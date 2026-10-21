using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Billing;

internal static class InvoiceMapper
{
    public static async Task<Invoice?> FindAsync(IUnitOfWork db, int id, CancellationToken cancellationToken) =>
        await db.Invoices
            .Include(i => i.Student)
            .Include(i => i.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(i => i.LineItems)
            .Include(i => i.Payments)
                .ThenInclude(p => p.ReceivedBy)
            .Include(i => i.DiscountChanges)
            .Include(i => i.CreditNotes)
            .Include(i => i.VoidChanges)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public static InvoiceDto ToDto(Invoice invoice)
    {
        var lines = invoice.LineItems
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Id)
            .Select(l => new InvoiceLineItemDto(
                l.Id,
                l.Description,
                l.Quantity,
                l.UnitAmount,
                l.LineTotal,
                l.SortOrder,
                l.FeePlanId))
            .ToList();
        var payments = invoice.Payments
            .OrderBy(p => p.PaidAt)
            .ThenBy(p => p.Id)
            .Select(p => new PaymentRecordDto(
                p.Id,
                p.InvoiceId == 0 ? invoice.Id : p.InvoiceId,
                p.Amount,
                p.PaidAt,
                p.Method.ToString(),
                p.ReferenceCode,
                p.ReceivedByUserId,
                p.ReceivedBy?.FullName ?? ""))
            .ToList();
        var discounts = invoice.DiscountChanges
            .OrderBy(c => c.ChangedAt)
            .ThenBy(c => c.Id)
            .Select(c => new InvoiceDiscountChangeDto(
                c.Id,
                c.FromAmount,
                c.ToAmount,
                c.Reason,
                c.ChangedAt,
                c.CreatedBy))
            .ToList();
        var creditNotes = invoice.CreditNotes
            .OrderBy(c => c.IssuedAt)
            .ThenBy(c => c.Id)
            .Select(c => new CreditNoteDto(
                c.Id,
                c.Amount,
                c.Reason,
                c.IssuedAt,
                c.CreatedBy))
            .ToList();
        var voids = invoice.VoidChanges
            .OrderBy(c => c.ChangedAt)
            .ThenBy(c => c.Id)
            .Select(c => new InvoiceVoidChangeDto(
                c.Id,
                c.FromStatus.ToString(),
                c.Reason,
                c.CreditNoteId,
                c.ChangedAt,
                c.CreatedBy))
            .ToList();
        return new InvoiceDto(
            invoice.Id,
            invoice.StudentUserId,
            invoice.Student?.FullName ?? "",
            invoice.Student?.Email ?? "",
            invoice.EnrollmentId,
            invoice.Enrollment?.ClassId,
            invoice.Enrollment?.Class?.Title,
            invoice.IssueDate,
            invoice.DueDate,
            invoice.Status.ToString(),
            invoice.TotalAmount,
            invoice.DiscountAmount,
            invoice.NetAmount,
            invoice.PaidAmount,
            invoice.RemainingAmount,
            invoice.Currency,
            lines,
            payments,
            discounts,
            creditNotes,
            voids,
            invoice.Student?.Phone);
    }
}


