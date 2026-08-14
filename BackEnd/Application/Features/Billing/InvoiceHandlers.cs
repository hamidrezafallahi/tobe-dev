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

public record GetBillingPolicyQuery : IRequest<ServiceResult<BillingPolicyDto>>;

public class GetBillingPolicyQueryHandler(IOptions<BillingOptions> billing)
    : IRequestHandler<GetBillingPolicyQuery, ServiceResult<BillingPolicyDto>>
{
    public Task<ServiceResult<BillingPolicyDto>> Handle(
        GetBillingPolicyQuery request,
        CancellationToken cancellationToken)
        => Task.FromResult(ServiceResult<BillingPolicyDto>.Ok(
            new BillingPolicyDto(billing.Value.ActivateOnPay)));
}

public record GetInvoicesQuery(
    int? ClassId,
    int? EnrollmentId,
    int? StudentUserId,
    string? Status = null,
    string? Q = null,
    bool Unpaid = false)
    : IRequest<ServiceResult<List<InvoiceDto>>>;

public class GetInvoicesQueryHandler(IAppDbContext db)
    : IRequestHandler<GetInvoicesQuery, ServiceResult<List<InvoiceDto>>>
{
    public async Task<ServiceResult<List<InvoiceDto>>> Handle(
        GetInvoicesQuery request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await InvoiceOverdueSweep.ApplyAsync(db, today, cancellationToken);

        var query = db.Invoices
            .Include(i => i.Student)
            .Include(i => i.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(i => i.LineItems)
            .Include(i => i.Payments)
                .ThenInclude(p => p.ReceivedBy)
            .AsQueryable();
        if (request.EnrollmentId is > 0)
            query = query.Where(i => i.EnrollmentId == request.EnrollmentId);
        if (request.StudentUserId is > 0)
            query = query.Where(i => i.StudentUserId == request.StudentUserId);
        if (request.ClassId is > 0)
            query = query.Where(i => i.Enrollment != null && i.Enrollment.ClassId == request.ClassId);
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<InvoiceStatus>(request.Status, true, out var status))
            query = query.Where(i => i.Status == status);
        if (request.Unpaid)
            query = query.Where(i =>
                i.Status == InvoiceStatus.Issued
                || i.Status == InvoiceStatus.PartiallyPaid
                || i.Status == InvoiceStatus.Overdue);
        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var term = request.Q.Trim().ToLower();
            query = query.Where(i =>
                i.Student.FullName.ToLower().Contains(term)
                || i.Student.Email.ToLower().Contains(term)
                || (i.Enrollment != null && i.Enrollment.Class.Title.ToLower().Contains(term)));
        }

        var overdueFirst = request.Unpaid
            || (Enum.TryParse<InvoiceStatus>(request.Status, true, out var sortStatus)
                && sortStatus == InvoiceStatus.Overdue);
        var rows = overdueFirst
            ? await query.OrderBy(i => i.DueDate).ThenBy(i => i.Id).ToListAsync(cancellationToken)
            : await query.OrderByDescending(i => i.IssueDate).ThenByDescending(i => i.Id)
                .ToListAsync(cancellationToken);
        return ServiceResult<List<InvoiceDto>>.Ok(rows.Select(InvoiceMapper.ToDto).ToList());
    }
}

public record GetInvoiceByIdQuery(int Id) : IRequest<ServiceResult<InvoiceDto>>;

public class GetInvoiceByIdQueryHandler(IAppDbContext db)
    : IRequestHandler<GetInvoiceByIdQuery, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        GetInvoiceByIdQuery request,
        CancellationToken cancellationToken)
    {
        var invoice = await InvoiceMapper.FindAsync(db, request.Id, cancellationToken);
        if (invoice is null)
            return ServiceResult<InvoiceDto>.NotFound("Invoice not found.");
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(invoice));
    }
}

public record IssueInvoiceFromEnrollmentCommand(int EnrollmentId, DateOnly? DueDate, int CurrentUserId)
    : IRequest<ServiceResult<InvoiceDto>>;

public class IssueInvoiceFromEnrollmentCommandHandler(IAppDbContext db)
    : IRequestHandler<IssueInvoiceFromEnrollmentCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        IssueInvoiceFromEnrollmentCommand request,
        CancellationToken cancellationToken)
    {
        if (request.EnrollmentId <= 0)
            return ServiceResult<InvoiceDto>.Failed("Enrollment is required.");

        var enrollment = await db.ClassEnrollments
            .Include(e => e.Class)
            .Include(e => e.Student)
            .FirstOrDefaultAsync(e => e.Id == request.EnrollmentId, cancellationToken);
        if (enrollment is null)
            return ServiceResult<InvoiceDto>.NotFound("Enrollment not found.");

        if (enrollment.Status is EnrollmentStatus.Dropped or EnrollmentStatus.TransferredOut)
            return ServiceResult<InvoiceDto>.Failed("Cannot issue an invoice for a dropped or transferred enrollment.");

        var openExists = await db.Invoices.AnyAsync(
            i => i.EnrollmentId == enrollment.Id && i.Status != InvoiceStatus.Void,
            cancellationToken);
        if (openExists)
            return ServiceResult<InvoiceDto>.Conflict("An invoice already exists for this enrollment.");

        var resolved = await FeePlanResolver.ResolveAsync(db, enrollment.Class, cancellationToken);
        if (!resolved.Exists || resolved.Amount is null || string.IsNullOrWhiteSpace(resolved.Title))
            return ServiceResult<InvoiceDto>.Failed("No fee plan is defined for this class.");

        var issueDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var dueDate = request.DueDate ?? Invoice.DefaultDueDate(issueDate);
        Invoice invoice;
        try
        {
            Invoice.EnsureDates(issueDate, dueDate);
            invoice = Invoice.IssueFromEnrollment(
                enrollment.Id,
                enrollment.StudentUserId,
                resolved.Currency ?? FeePlan.DefaultCurrency,
                issueDate,
                dueDate,
                [new InvoiceLineDraft(resolved.Title!, resolved.Amount.Value, 1, resolved.FeePlanId)],
                request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<InvoiceDto>.Failed(ex.Message);
        }

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(cancellationToken);

        var loaded = await InvoiceMapper.FindAsync(db, invoice.Id, cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}

public record RecordInvoicePaymentCommand(
    int InvoiceId,
    decimal Amount,
    string Method,
    string? ReferenceCode,
    DateTime? PaidAt,
    int CurrentUserId)
    : IRequest<ServiceResult<InvoiceDto>>;

public class RecordInvoicePaymentCommandHandler(IAppDbContext db, IOptions<BillingOptions> billing)
    : IRequestHandler<RecordInvoicePaymentCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        RecordInvoicePaymentCommand request,
        CancellationToken cancellationToken)
    {
        var invoice = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
        if (invoice is null)
            return ServiceResult<InvoiceDto>.NotFound("Invoice not found.");

        if (!Enum.TryParse<PaymentMethod>(request.Method, ignoreCase: true, out var method))
            return ServiceResult<InvoiceDto>.Failed("Payment method must be Cash, Card, or Transfer.");

        try
        {
            invoice.RecordManualPayment(
                request.Amount,
                method,
                request.CurrentUserId,
                request.ReferenceCode,
                request.PaidAt,
                request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<InvoiceDto>.Failed(ex.Message);
        }

        if (billing.Value.ActivateOnPay)
            await ActivateOnPayEnrollment.TryActivateAsync(db, invoice, request.CurrentUserId, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        var loaded = await InvoiceMapper.FindAsync(db, invoice.Id, cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}

public record SweepOverdueInvoicesCommand : IRequest<ServiceResult<OverdueSweepResultDto>>;

public class SweepOverdueInvoicesCommandHandler(IAppDbContext db)
    : IRequestHandler<SweepOverdueInvoicesCommand, ServiceResult<OverdueSweepResultDto>>
{
    public async Task<ServiceResult<OverdueSweepResultDto>> Handle(
        SweepOverdueInvoicesCommand request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var marked = await InvoiceOverdueSweep.ApplyAsync(db, today, cancellationToken);
        return ServiceResult<OverdueSweepResultDto>.Ok(new OverdueSweepResultDto(marked));
    }
}

public record GetPaymentReceiptPdfQuery(int InvoiceId, int PaymentId)
    : IRequest<ServiceResult<ReceiptPdfFileDto>>;

public class GetPaymentReceiptPdfQueryHandler(IAppDbContext db, IReceiptPdfGenerator pdf)
    : IRequestHandler<GetPaymentReceiptPdfQuery, ServiceResult<ReceiptPdfFileDto>>
{
    public async Task<ServiceResult<ReceiptPdfFileDto>> Handle(
        GetPaymentReceiptPdfQuery request,
        CancellationToken cancellationToken)
    {
        var invoice = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
        if (invoice is null)
            return ServiceResult<ReceiptPdfFileDto>.NotFound("Invoice not found.");

        var payment = invoice.Payments.FirstOrDefault(p => p.Id == request.PaymentId);
        if (payment is null)
            return ServiceResult<ReceiptPdfFileDto>.NotFound("Payment not found.");

        var bytes = pdf.Generate(new PaymentReceiptModel(
            payment.Id,
            invoice.Id,
            invoice.Student?.FullName ?? "",
            invoice.Student?.Email ?? "",
            invoice.Enrollment?.Class?.Title,
            payment.Amount,
            invoice.Currency,
            payment.Method.ToString(),
            payment.ReferenceCode,
            payment.PaidAt,
            payment.ReceivedBy?.FullName ?? "",
            invoice.NetAmount,
            invoice.PaidAmount,
            invoice.RemainingAmount));

        return ServiceResult<ReceiptPdfFileDto>.Ok(
            new ReceiptPdfFileDto(bytes, $"receipt-{payment.Id}.pdf"));
    }
}

public record GetInvoicePdfQuery(int InvoiceId) : IRequest<ServiceResult<InvoicePdfFileDto>>;

public class GetInvoicePdfQueryHandler(IAppDbContext db, IInvoicePdfGenerator pdf)
    : IRequestHandler<GetInvoicePdfQuery, ServiceResult<InvoicePdfFileDto>>
{
    public async Task<ServiceResult<InvoicePdfFileDto>> Handle(
        GetInvoicePdfQuery request,
        CancellationToken cancellationToken)
    {
        var invoice = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
        if (invoice is null)
            return ServiceResult<InvoicePdfFileDto>.NotFound("Invoice not found.");

        var lines = invoice.LineItems
            .Where(l => !l.IsDeleted)
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Id)
            .Select(l => new InvoicePdfLineModel(l.Description, l.Quantity, l.UnitAmount, l.LineTotal))
            .ToList();

        var bytes = pdf.Generate(new InvoicePdfModel(
            invoice.Id,
            invoice.Student?.FullName ?? "",
            invoice.Student?.Email ?? "",
            invoice.Enrollment?.Class?.Title,
            invoice.IssueDate,
            invoice.DueDate,
            invoice.Status.ToString(),
            invoice.Currency,
            lines,
            invoice.TotalAmount,
            invoice.DiscountAmount,
            invoice.NetAmount,
            invoice.PaidAmount,
            invoice.RemainingAmount));

        return ServiceResult<InvoicePdfFileDto>.Ok(
            new InvoicePdfFileDto(bytes, $"invoice-{invoice.Id}.pdf"));
    }
}

internal static class InvoiceMapper
{
    public static async Task<Invoice?> FindAsync(IAppDbContext db, int id, CancellationToken cancellationToken) =>
        await db.Invoices
            .Include(i => i.Student)
            .Include(i => i.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(i => i.LineItems)
            .Include(i => i.Payments)
                .ThenInclude(p => p.ReceivedBy)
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
            payments);
    }
}
