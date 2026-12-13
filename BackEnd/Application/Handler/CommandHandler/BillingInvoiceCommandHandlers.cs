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

public class IssueInvoiceFromEnrollmentCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
    IOptions<BillingOptions> billing,
    IClassPlanningWriteScope writes)
    : IRequestHandler<IssueInvoiceFromEnrollmentCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        IssueInvoiceFromEnrollmentCommand request,
        CancellationToken cancellationToken)
    {
        if (request.EnrollmentId <= 0)
            return ServiceResult<InvoiceDto>.Failed("Enrollment is required.");

        // Share the fee-upsert lock so resolution and issue use a coherent tariff snapshot.
        await using var tx = await writes.BeginAsync(cancellationToken);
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
        if (billing.Value.ActivateOnPay)
            await ActivateOnPayEnrollment.TryActivateAsync(db, invoice, request.CurrentUserId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await tx.DisposeAsync();

        await notifier.InvoiceIssuedAsync(invoice, enrollment.Class.Title);

        var loaded = await InvoiceMapper.FindAsync(db, invoice.Id, cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}

public class RecordInvoicePaymentCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
    IOptions<BillingOptions> billing,
    IAuditLogWriter auditLog)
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

        var beforeStatus = invoice.Status.ToString();
        var beforeRemaining = invoice.RemainingAmount;

        PaymentRecord payment;
        try
        {
            payment = invoice.RecordManualPayment(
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

        await auditLog.WriteAsync(
            AuditActions.PaymentRecorded,
            AuditEntityTypes.Invoice,
            invoice.Id,
            request.CurrentUserId,
            before: new { Status = beforeStatus, RemainingAmount = beforeRemaining },
            after: new
            {
                Status = invoice.Status.ToString(),
                RemainingAmount = invoice.RemainingAmount,
                Amount = request.Amount,
                Method = method.ToString(),
                request.ReferenceCode
            },
            cancellationToken);

        await notifier.PaymentRecordedAsync(invoice, payment, request.CurrentUserId);

        var loaded = await InvoiceMapper.FindAsync(db, invoice.Id, cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}

public class StartOnlinePaymentCommandHandler(IUnitOfWork db, IOptions<BillingOptions> billing)
    : IRequestHandler<StartOnlinePaymentCommand, ServiceResult<StartOnlinePaymentResultDto>>
{
    public async Task<ServiceResult<StartOnlinePaymentResultDto>> Handle(
        StartOnlinePaymentCommand request,
        CancellationToken cancellationToken)
    {
        if (!billing.Value.OnlineGatewayEnabled)
            return ServiceResult<StartOnlinePaymentResultDto>.Failed("Online gateway is disabled.");

        var invoice = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
        if (invoice is null || (request.OwnerStudentUserId is int owner && invoice.StudentUserId != owner))
            return ServiceResult<StartOnlinePaymentResultDto>.NotFound("Invoice not found.");

        var amount = request.Amount ?? invoice.RemainingAmount;
        OnlinePaymentIntent intent;
        try
        {
            intent = OnlinePaymentIntent.Start(invoice, amount, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<StartOnlinePaymentResultDto>.Failed(ex.Message);
        }

        db.OnlinePaymentIntents.Add(intent);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<StartOnlinePaymentResultDto>.Ok(new StartOnlinePaymentResultDto(
            intent.Authority,
            intent.Amount,
            invoice.Currency,
            intent.ExpiresAt,
            $"/dashboard/payments/sandbox?authority={Uri.EscapeDataString(intent.Authority)}"));
    }
}

public class VerifyOnlinePaymentCommandHandler(
    IUnitOfWork db,
    IOptions<BillingOptions> billing,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<VerifyOnlinePaymentCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        VerifyOnlinePaymentCommand request,
        CancellationToken cancellationToken)
    {
        if (!billing.Value.OnlineGatewayEnabled)
            return ServiceResult<InvoiceDto>.Failed("Online gateway is disabled.");

        if (string.IsNullOrWhiteSpace(request.Authority))
            return ServiceResult<InvoiceDto>.Failed("Authority is required.");

        var authority = request.Authority.Trim();
        var intent = await db.OnlinePaymentIntents
            .Include(i => i.Invoice)
                .ThenInclude(inv => inv.Payments)
            .Include(i => i.Invoice)
                .ThenInclude(inv => inv.Enrollment)
            .FirstOrDefaultAsync(i => i.Authority == authority, cancellationToken);
        if (intent is null || (request.OwnerStudentUserId is int owner && intent.Invoice.StudentUserId != owner))
            return ServiceResult<InvoiceDto>.NotFound("Online payment intent not found.");

        PaymentRecord payment;
        try
        {
            if (!request.Success)
            {
                intent.MarkFailed(request.CurrentUserId);
                await db.SaveChangesAsync(cancellationToken);
                var failedInvoice = await InvoiceMapper.FindAsync(db, intent.InvoiceId, cancellationToken);
                return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(failedInvoice!));
            }

            intent.EnsurePayable();
            var invoice = intent.Invoice;
            payment = invoice.RecordOnlineGatewayPayment(
                intent.Amount,
                intent.Authority,
                request.CurrentUserId,
                DateTime.UtcNow,
                request.CurrentUserId);
            intent.MarkPaid(request.CurrentUserId);

            if (billing.Value.ActivateOnPay)
                await ActivateOnPayEnrollment.TryActivateAsync(db, invoice, request.CurrentUserId, cancellationToken);
        }
        catch (DomainException ex)
        {
            return ServiceResult<InvoiceDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        await notifier.PaymentRecordedAsync(intent.Invoice, payment, request.CurrentUserId);
        var loaded = await InvoiceMapper.FindAsync(db, intent.InvoiceId, cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}

public class SweepOverdueInvoicesCommandHandler(IUnitOfWork db)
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

public class ApplyInvoiceDiscountCommandHandler(IUnitOfWork db, IOptions<BillingOptions> billing)
    : IRequestHandler<ApplyInvoiceDiscountCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        ApplyInvoiceDiscountCommand request,
        CancellationToken cancellationToken)
    {
        var invoice = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
        if (invoice is null)
            return ServiceResult<InvoiceDto>.NotFound("Invoice not found.");

        try
        {
            invoice.ApplyDiscount(request.DiscountAmount, request.Reason, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<InvoiceDto>.Failed(ex.Message);
        }

        // A discount may settle the entire remaining balance, including a free class.
        if (billing.Value.ActivateOnPay)
            await ActivateOnPayEnrollment.TryActivateAsync(db, invoice, request.CurrentUserId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var loaded = await InvoiceMapper.FindAsync(db, invoice.Id, cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}

public class VoidInvoiceCommandHandler(IUnitOfWork db)
    : IRequestHandler<VoidInvoiceCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        VoidInvoiceCommand request,
        CancellationToken cancellationToken)
    {
        var invoice = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
        if (invoice is null)
            return ServiceResult<InvoiceDto>.NotFound("Invoice not found.");

        try
        {
            invoice.Void(request.Reason, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<InvoiceDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        var loaded = await InvoiceMapper.FindAsync(db, invoice.Id, cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}


