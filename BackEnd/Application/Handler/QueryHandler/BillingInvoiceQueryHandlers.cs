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

public class GetBillingPolicyQueryHandler(IOptions<BillingOptions> billing)
    : IRequestHandler<GetBillingPolicyQuery, ServiceResult<BillingPolicyDto>>
{
    public Task<ServiceResult<BillingPolicyDto>> Handle(
        GetBillingPolicyQuery request,
        CancellationToken cancellationToken)
        => Task.FromResult(ServiceResult<BillingPolicyDto>.Ok(
            new BillingPolicyDto(
                billing.Value.ActivateOnPay,
                billing.Value.OnlineGatewayEnabled)));
}

public class GetMyInvoicesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetMyInvoicesQuery, ServiceResult<List<InvoiceDto>>>
{
    public async Task<ServiceResult<List<InvoiceDto>>> Handle(
        GetMyInvoicesQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<InvoiceDto>>.NotFound("User not found.");
        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<List<InvoiceDto>>.Forbidden("Only students can view their invoices.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await InvoiceOverdueSweep.ApplyAsync(db, today, cancellationToken);

        var rows = await db.Invoices
            .Include(i => i.Student)
            .Include(i => i.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(i => i.LineItems)
            .Include(i => i.Payments)
                .ThenInclude(p => p.ReceivedBy)
            .Include(i => i.DiscountChanges)
            .Include(i => i.CreditNotes)
            .Include(i => i.VoidChanges)
            .Where(i => i.StudentUserId == request.CurrentUserId)
            .OrderByDescending(i => i.IssueDate)
            .ThenByDescending(i => i.Id)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<InvoiceDto>>.Ok(rows.Select(InvoiceMapper.ToDto).ToList());
    }
}

public class GetInvoicesQueryHandler(IUnitOfWork db)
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
            .Include(i => i.DiscountChanges)
            .Include(i => i.CreditNotes)
            .Include(i => i.VoidChanges)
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
                (i.Student.FirstName + " " + i.Student.LastName).ToLower().Contains(term)
                || (i.Student.Email != null && i.Student.Email.ToLower().Contains(term))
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

public class GetInvoiceByIdQueryHandler(IUnitOfWork db)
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

public class GetPaymentReceiptPdfQueryHandler(IUnitOfWork db, IReceiptPdfGenerator pdf)
    : IRequestHandler<GetPaymentReceiptPdfQuery, ServiceResult<ReceiptPdfFileDto>>
{
    public async Task<ServiceResult<ReceiptPdfFileDto>> Handle(
        GetPaymentReceiptPdfQuery request,
        CancellationToken cancellationToken)
    {
        var invoice = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
        if (invoice is null || (request.OwnerStudentUserId is int owner && invoice.StudentUserId != owner))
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

public class GetTermRevenueQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetTermRevenueQuery, ServiceResult<TermRevenueReportDto>>
{
    public async Task<ServiceResult<TermRevenueReportDto>> Handle(
        GetTermRevenueQuery request,
        CancellationToken cancellationToken)
    {
        if (request.TermId <= 0)
            return ServiceResult<TermRevenueReportDto>.Failed("Term is required.");

        var term = await db.AcademicTerms
            .FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<TermRevenueReportDto>.NotFound("Term not found.");

        var from = request.From ?? term.StartDate;
        var to = request.To ?? term.EndDate;
        if (to < from)
            return ServiceResult<TermRevenueReportDto>.Failed("To date cannot be before from date.");

        // Inclusive calendar-day range in UTC (PaidAt / IssuedAt stored as UTC).
        var fromUtc = DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var toExclusiveUtc = DateTime.SpecifyKind(to.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

        var payments = await db.PaymentRecords
            .Include(p => p.Invoice)
                .ThenInclude(i => i.Enrollment)
                    .ThenInclude(e => e!.Class)
            .Where(p =>
                p.Invoice.Enrollment != null
                && p.Invoice.Enrollment.Class.TermId == term.Id
                && p.PaidAt >= fromUtc
                && p.PaidAt < toExclusiveUtc)
            .ToListAsync(cancellationToken);

        var creditNotes = await db.CreditNotes
            .Include(c => c.Invoice)
                .ThenInclude(i => i.Enrollment)
                    .ThenInclude(e => e!.Class)
            .Where(c =>
                c.Invoice.Enrollment != null
                && c.Invoice.Enrollment.Class.TermId == term.Id
                && c.IssuedAt >= fromUtc
                && c.IssuedAt < toExclusiveUtc)
            .ToListAsync(cancellationToken);

        var paidTotal = payments.Sum(p => p.Amount);
        var creditTotal = creditNotes.Sum(c => c.Amount);
        var byMethod = payments
            .GroupBy(p => p.Method.ToString())
            .OrderBy(g => g.Key)
            .Select(g => new TermRevenueMethodBreakdownDto(g.Key, g.Sum(p => p.Amount), g.Count()))
            .ToList();

        var currency = payments
            .Select(p => p.Invoice.Currency)
            .FirstOrDefault(c => !string.IsNullOrWhiteSpace(c))
            ?? FeePlan.DefaultCurrency;

        // Term invoices (not void): invoiced vs collected vs outstanding, discounts kept apart from income.
        var invoices = await db.Invoices.AsNoTracking()
            .Include(i => i.Payments)
            .Include(i => i.Enrollment)
                .ThenInclude(e => e!.Class)
                    .ThenInclude(c => c.Course)
            .Include(i => i.Enrollment)
                .ThenInclude(e => e!.Class)
                    .ThenInclude(c => c.Program)
            .Where(i => i.Enrollment != null
                && i.Enrollment.Class.TermId == term.Id
                && i.Status != InvoiceStatus.Void
                && i.Status != InvoiceStatus.Draft)
            .ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var byCourse = invoices
            .GroupBy(i => i.Enrollment!.Class.Course?.Name ?? i.Enrollment!.Class.Title)
            .Select(g => new TermRevenueCourseDto(
                g.Key,
                g.Sum(i => i.NetAmount),
                g.Sum(i => i.PaidAmount),
                g.Sum(i => Math.Max(0, i.RemainingAmount)),
                g.Count()))
            .OrderByDescending(c => c.Invoiced)
            .ToList();

        // Group by stable program identity, not display name or course/class title.
        // Keep the null group explicit so all term invoices remain represented.
        var byProgram = invoices
            .GroupBy(i => i.Enrollment!.Class.ProgramId)
            .Select(g => new TermRevenueProgramDto(
                g.Key,
                g.First().Enrollment!.Class.Program?.Name,
                g.Sum(i => i.NetAmount),
                g.Sum(i => i.PaidAmount),
                g.Sum(i => Math.Max(0, i.RemainingAmount)),
                g.Count()))
            .OrderByDescending(g => g.Invoiced).ThenBy(g => g.ProgramId)
            .ToList();

        return ServiceResult<TermRevenueReportDto>.Ok(new TermRevenueReportDto(
            term.Id,
            term.Name,
            term.Code,
            from,
            to,
            currency,
            paidTotal,
            payments.Count,
            creditTotal,
            creditNotes.Count,
            paidTotal - creditTotal,
            byMethod,
            invoices.Sum(i => i.NetAmount),
            invoices.Count,
            invoices.Sum(i => Math.Max(0, i.RemainingAmount)),
            invoices.Where(i => i.RemainingAmount > 0 && (i.Status == InvoiceStatus.Overdue || i.DueDate < today)).Sum(i => i.RemainingAmount),
            invoices.Sum(i => i.DiscountAmount),
            invoices.Count(i => i.DiscountAmount > 0),
            byCourse, byProgram));
    }
}

public class GetInvoicePdfQueryHandler(IUnitOfWork db, IInvoicePdfGenerator pdf)
    : IRequestHandler<GetInvoicePdfQuery, ServiceResult<InvoicePdfFileDto>>
{
    public async Task<ServiceResult<InvoicePdfFileDto>> Handle(
        GetInvoicePdfQuery request,
        CancellationToken cancellationToken)
    {
        var invoice = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
        if (invoice is null || (request.OwnerStudentUserId is int owner && invoice.StudentUserId != owner))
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


