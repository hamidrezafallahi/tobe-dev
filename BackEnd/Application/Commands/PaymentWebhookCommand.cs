using System.Text.Json;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public record PaymentWebhookCommand(string Signature, string RawBody) : IRequest<ServiceResult<object>>;

public sealed class PaymentWebhookHandler(IUnitOfWork db, IPaymentSettingsProtector protector,
    IPaymentWebhookAuthenticator authenticator, ISender sender) : IRequestHandler<PaymentWebhookCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(PaymentWebhookCommand request, CancellationToken ct)
    {
        var setting = await db.PaymentProviderSettings.AsNoTracking().FirstOrDefaultAsync(p => p.ProviderKey == "kartik", ct);
        if (setting?.EncryptedSettings == null) return ServiceResult<object>.Failed("Provider is not configured.");
        var credentials = JsonSerializer.Deserialize<PaymentProviderCredentials>(protector.Unprotect(setting.EncryptedSettings))!;
        if (!authenticator.IsValid(credentials.WebhookSecret, request.Signature, request.RawBody))
            return ServiceResult<object>.Failed("Invalid webhook signature.");
        JsonDocument document;
        try { document = JsonDocument.Parse(request.RawBody); }
        catch (JsonException) { return ServiceResult<object>.Failed("Invalid webhook JSON."); }
        using (document)
        {
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var type)) return ServiceResult<object>.Failed("Missing event type.");
            if (type.GetString() != "payment.paid") return ServiceResult<object>.Ok(new { received = true });
            var payment = root.GetProperty("data").GetProperty("payment");
            var reference = payment.GetProperty("id").GetString();
            var transaction = await db.PaymentTransactions.AsNoTracking().FirstOrDefaultAsync(t => t.ProviderKey == "kartik" && t.ProviderReference == reference, ct);
            if (transaction == null) return ServiceResult<object>.Failed("Payment transaction is not yet available; retry delivery.");
            var intent = await db.OnlinePaymentIntents.AsNoTracking().FirstAsync(i => i.Id == transaction.OnlinePaymentIntentId, ct);
            if (intent.CreatedBy is not int actor) return ServiceResult<object>.Failed("Payment initiator is unavailable.");
            var result = await sender.Send(new VerifyOnlinePaymentCommand(reference!, true, actor), ct);
            return result.IsSuccess ? ServiceResult<object>.Ok(new { received = true }) : ServiceResult<object>.Failed("Payment verification failed; retry delivery.");
        }
    }
}
