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
    IClassPlanningWriteScope writes,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
    IOptions<BillingOptions> billing)
    : IRequestHandler<RecordInvoicePaymentCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        RecordInvoicePaymentCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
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

        db.AuditLogs.Add(AuditLog.Create(AuditActions.PaymentRecorded, AuditEntityTypes.Invoice, invoice.Id, request.CurrentUserId,
            System.Text.Json.JsonSerializer.Serialize(new { Status = beforeStatus, RemainingAmount = beforeRemaining }),
            System.Text.Json.JsonSerializer.Serialize(new { Status = invoice.Status.ToString(), invoice.RemainingAmount, request.Amount, Method = method.ToString(), request.ReferenceCode })));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await notifier.PaymentRecordedAsync(invoice, payment, request.CurrentUserId);

        var loaded = await InvoiceMapper.FindAsync(db, invoice.Id, cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}

public class StartOnlinePaymentCommandHandler(IUnitOfWork db, IOptions<BillingOptions> billing,
    IPaymentSettingsProtector protector, IEnumerable<IPaymentProvider> providers, IOptions<SmtpOptions> site,
    IClassPlanningWriteScope writes)
    : IRequestHandler<StartOnlinePaymentCommand, ServiceResult<StartOnlinePaymentResultDto>>
{
    public async Task<ServiceResult<StartOnlinePaymentResultDto>> Handle(
        StartOnlinePaymentCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var setting = await db.PaymentProviderSettings.FirstOrDefaultAsync(p => p.IsActive && p.IsEnabled, cancellationToken);
        if (setting != null)
        {
            var target = await InvoiceMapper.FindAsync(db, request.InvoiceId, cancellationToken);
            if (target == null || (request.OwnerStudentUserId is int student && student != target.StudentUserId))
                return ServiceResult<StartOnlinePaymentResultDto>.NotFound("Invoice not found.");
            if (target.Currency != "IRR")
                return ServiceResult<StartOnlinePaymentResultDto>.Failed("Kartik payments require IRR invoices.");
            var price = request.Amount ?? target.RemainingAmount;
            if (price != decimal.Truncate(price) || price % 10 != 0)
                return ServiceResult<StartOnlinePaymentResultDto>.Failed("Amount must be a whole multiple of 10 rials.");
            var callback = site.Value.SiteUrl?.TrimEnd('/') + "/dashboard/payments/callback";
            if (!Uri.TryCreate(callback, UriKind.Absolute, out var callbackUri) || callbackUri.Scheme != "https")
                return ServiceResult<StartOnlinePaymentResultDto>.Failed("A public HTTPS SiteUrl is required.");
            var provider = providers.Single(p => p.Key == setting.ProviderKey);
            var credentials = System.Text.Json.JsonSerializer.Deserialize<PaymentProviderCredentials>(protector.Unprotect(setting.EncryptedSettings!))!.ApiKey;
            var awaiting = await db.PaymentTransactions.Include(t => t.Intent)
                .FirstOrDefaultAsync(t => t.InvoiceId == target.Id && t.Status == "AwaitingVerification", cancellationToken);
            if (awaiting != null)
            {
                if (awaiting.Amount != price || awaiting.Currency != target.Currency)
                    return ServiceResult<StartOnlinePaymentResultDto>.Conflict("Reconcile the existing pending payment before changing its amount.");
                var previous = await provider.ReadAsync(credentials, awaiting.ProviderReference!, cancellationToken);
                if (previous.Reference != awaiting.ProviderReference || previous.OrderId != awaiting.IdempotencyKey || previous.PriceRial != price)
                    return ServiceResult<StartOnlinePaymentResultDto>.Failed("Existing provider payment does not match invoice.");
                return ServiceResult<StartOnlinePaymentResultDto>.Ok(new(awaiting.Intent.Authority, price, target.Currency, previous.ExpiresAt, previous.PayUrl));
            }
            var pending = OnlinePaymentIntent.Start(target, price, request.CurrentUserId, TimeSpan.FromHours(48));
            db.OnlinePaymentIntents.Add(pending);
            await db.SaveChangesAsync(cancellationToken);
            var orderId = pending.Authority;
            var result = await provider.CreateAsync(System.Text.Json.JsonSerializer.Deserialize<PaymentProviderCredentials>(protector.Unprotect(setting.EncryptedSettings!))!.ApiKey, orderId, price, callback, cancellationToken);
            if (result.PriceRial != price || result.OrderId != orderId)
                return ServiceResult<StartOnlinePaymentResultDto>.Failed("Provider payment does not match invoice.");
            var existing = await db.PaymentTransactions.FirstOrDefaultAsync(t => t.ProviderKey == provider.Key && t.ProviderReference == result.Reference, cancellationToken);
            if (existing != null)
            {
                var previous = await db.OnlinePaymentIntents.FirstAsync(i => i.Id == existing.OnlinePaymentIntentId, cancellationToken);
                return ServiceResult<StartOnlinePaymentResultDto>.Ok(new(previous.Authority, price, target.Currency, result.ExpiresAt, result.PayUrl));
            }
            var transaction = PaymentTransaction.Start(target.Id, pending.Id, provider.Key, orderId, price, target.Currency, request.CurrentUserId);
            transaction.MarkInitiated(result.Reference, request.CurrentUserId);
            transaction.RecordProviderPayableAmount(result.PayableRial, request.CurrentUserId);
            db.PaymentTransactions.Add(transaction);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return ServiceResult<StartOnlinePaymentResultDto>.Ok(new(pending.Authority, price, target.Currency, result.ExpiresAt, result.PayUrl));
        }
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
        await tx.CommitAsync(cancellationToken);

        return ServiceResult<StartOnlinePaymentResultDto>.Ok(new StartOnlinePaymentResultDto(
            intent.Authority,
            intent.Amount,
            invoice.Currency,
            intent.ExpiresAt,
            $"/dashboard/payments/sandbox?authority={Uri.EscapeDataString(intent.Authority)}"));
    }
}

public class VerifyOnlinePaymentCommandHandler(
    IPaymentSettingsProtector protector,
    IEnumerable<IPaymentProvider> providers,
    IUnitOfWork db,
    IClassPlanningWriteScope writes,
    IOptions<BillingOptions> billing,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<VerifyOnlinePaymentCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        VerifyOnlinePaymentCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Authority))
            return ServiceResult<InvoiceDto>.Failed("Authority is required.");

        var authority = request.Authority.Trim();
        var providerTransaction = await db.PaymentTransactions.FirstOrDefaultAsync(t => t.ProviderReference == authority, cancellationToken);
        var providerIntentId = providerTransaction?.OnlinePaymentIntentId ?? 0;
        var intent = await db.OnlinePaymentIntents
            .Include(i => i.Invoice)
                .ThenInclude(inv => inv.Payments)
            .Include(i => i.Invoice)
                .ThenInclude(inv => inv.Enrollment)
            .FirstOrDefaultAsync(i => i.Authority == authority || i.Id == providerIntentId, cancellationToken);
        if (intent is null || (request.OwnerStudentUserId is int owner && intent.Invoice.StudentUserId != owner))
            return ServiceResult<InvoiceDto>.NotFound("Online payment intent not found.");

        PaymentRecord payment;
        try
        {
            providerTransaction ??= await db.PaymentTransactions.FirstOrDefaultAsync(t => t.OnlinePaymentIntentId == intent.Id, cancellationToken);
            if (providerTransaction != null)
            {
                if (providerTransaction.Status == "Settled")
                    return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(intent.Invoice));
                var setting = await db.PaymentProviderSettings.FirstAsync(p => p.ProviderKey == providerTransaction.ProviderKey, cancellationToken);
                var provider = providers.Single(p => p.Key == setting.ProviderKey);
                var verified = await provider.VerifyAsync(System.Text.Json.JsonSerializer.Deserialize<PaymentProviderCredentials>(protector.Unprotect(setting.EncryptedSettings!))!.ApiKey, providerTransaction.ProviderReference!,
                    providerTransaction.IdempotencyKey, intent.Amount, cancellationToken);
                if (!verified.Verified && verified.Status is "expired" or "canceled")
                {
                    providerTransaction.MarkFailed(verified.Status, request.CurrentUserId);
                    await db.SaveChangesAsync(cancellationToken);
                    await tx.CommitAsync(cancellationToken);
                    return ServiceResult<InvoiceDto>.Failed("Provider payment expired or was canceled.");
                }
                if (!verified.Verified || verified.Status != "paid" || verified.Reference != providerTransaction.ProviderReference
                    || verified.OrderId != providerTransaction.IdempotencyKey || verified.PriceRial != intent.Amount
                    || verified.PayableRial != providerTransaction.ProviderPayableAmount
                    || providerTransaction.Currency != intent.Invoice.Currency || providerTransaction.Amount != intent.Amount)
                    return ServiceResult<InvoiceDto>.Failed("Provider has not verified the expected payment.");
                providerTransaction.MarkSettled(verified.Reference, request.CurrentUserId);
            }
            else if (!billing.Value.OnlineGatewayEnabled)
                return ServiceResult<InvoiceDto>.Failed("Online gateway is disabled.");
            if (providerTransaction == null && !request.Success)
            {
                intent.MarkFailed(request.CurrentUserId);
                await db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                var failedInvoice = await InvoiceMapper.FindAsync(db, intent.InvoiceId, cancellationToken);
                return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(failedInvoice!));
            }

            if (providerTransaction == null) intent.EnsurePayable();
            var invoice = intent.Invoice;
            payment = invoice.RecordOnlineGatewayPayment(
                intent.Amount,
                providerTransaction?.ProviderReference ?? intent.Authority,
                request.CurrentUserId,
                DateTime.UtcNow,
                request.CurrentUserId);
            if (providerTransaction == null) intent.MarkPaid(request.CurrentUserId);
            else intent.MarkProviderVerifiedPaid(request.CurrentUserId);

            if (billing.Value.ActivateOnPay)
                await ActivateOnPayEnrollment.TryActivateAsync(db, invoice, request.CurrentUserId, cancellationToken);
        }
        catch (DomainException ex)
        {
            return ServiceResult<InvoiceDto>.Failed(ex.Message);
        }

        db.AuditLogs.Add(AuditLog.Create("OnlinePaymentSettled", "Invoice", intent.InvoiceId,
            request.CurrentUserId, afterJson: System.Text.Json.JsonSerializer.Serialize(new {
                intent.Amount, intent.Invoice.Currency, Provider = providerTransaction?.ProviderKey,
                Reference = providerTransaction?.ProviderReference ?? intent.Authority })));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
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

public class ApplyInvoiceDiscountCommandHandler(IUnitOfWork db, IOptions<BillingOptions> billing, IClassPlanningWriteScope writes)
    : IRequestHandler<ApplyInvoiceDiscountCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        ApplyInvoiceDiscountCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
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
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}

public class VoidInvoiceCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<VoidInvoiceCommand, ServiceResult<InvoiceDto>>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(
        VoidInvoiceCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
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
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<InvoiceDto>.Ok(InvoiceMapper.ToDto(loaded!));
    }
}


