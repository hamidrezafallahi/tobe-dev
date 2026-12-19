using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace LanguageInstitute.Application.Features.Billing;

public record PaymentProviderCredentials(string ApiKey, string WebhookSecret);

public record PaymentProviderStatus(string ProviderKey, string DisplayName, bool Enabled, bool Active,
    bool Configured, string LastCheckStatus, DateTime? LastCheckedAt);
public record GetPaymentProviders : IRequest<ServiceResult<List<PaymentProviderStatus>>>;
public sealed class GetPaymentProvidersHandler(IUnitOfWork db) : IRequestHandler<GetPaymentProviders, ServiceResult<List<PaymentProviderStatus>>>
{
    public async Task<ServiceResult<List<PaymentProviderStatus>>> Handle(GetPaymentProviders request, CancellationToken ct)
        => ServiceResult<List<PaymentProviderStatus>>.Ok(await db.PaymentProviderSettings.AsNoTracking()
            .OrderBy(p => p.ProviderKey).Select(p => new PaymentProviderStatus(p.ProviderKey, p.DisplayName,
                p.IsEnabled, p.IsActive, p.EncryptedSettings != null && p.ConfiguredAt != null,
                p.LastCheckStatus, p.LastCheckedAt)).ToListAsync(ct));
}

public record ConfigurePaymentProvider(string ProviderKey, string Credentials, bool Enabled, int CurrentUserId)
    : IRequest<ServiceResult<object>>;

public sealed class ConfigurePaymentProviderHandler(IUnitOfWork db, IPaymentSettingsProtector protector,
    IClassPlanningWriteScope writes, IEnumerable<IPaymentProvider> providers) : IRequestHandler<ConfigurePaymentProvider, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(ConfigurePaymentProvider request, CancellationToken ct)
    {
        if (request.ProviderKey != "kartik" || string.IsNullOrWhiteSpace(request.Credentials))
            return ServiceResult<object>.Failed("Valid Kartik credentials are required.");
        PaymentProviderCredentials? credentials;
        try { credentials = JsonSerializer.Deserialize<PaymentProviderCredentials>(request.Credentials); }
        catch (JsonException) { return ServiceResult<object>.Failed("Invalid provider credentials."); }
        if (credentials == null || !(credentials.ApiKey.StartsWith("kartik_live_") || credentials.ApiKey.StartsWith("kartik_test_"))
            || !credentials.WebhookSecret.StartsWith("whsec_"))
            return ServiceResult<object>.Failed("API key and webhook signing secret are required.");
        if (request.Enabled)
        {
            try
            {
                if (!await providers.Single(p => p.Key == request.ProviderKey).CheckAsync(credentials.ApiKey, ct))
                    return ServiceResult<object>.Failed("Provider credentials are not ready to accept payments.");
            }
            catch (HttpRequestException) { return ServiceResult<object>.Failed("Provider readiness check failed."); }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return ServiceResult<object>.Failed("Provider readiness check timed out."); }
        }
        await using var tx = await writes.BeginAsync(ct);
        var setting = await db.PaymentProviderSettings.FirstOrDefaultAsync(p => p.ProviderKey == request.ProviderKey, ct);
        if (setting == null)
        {
            setting = PaymentProviderSetting.Register(request.ProviderKey, "Kartik", currentUserId: request.CurrentUserId);
            db.PaymentProviderSettings.Add(setting);
        }
        setting.Configure(protector.Protect(request.Credentials), request.Enabled, request.CurrentUserId);
        setting.Activate(request.Enabled, request.CurrentUserId);
        setting.RecordCheck(request.Enabled ? "Ready" : "NotChecked", null, request.CurrentUserId);
        await db.SaveChangesAsync(ct);
        db.AuditLogs.Add(AuditLog.Create("PaymentProviderConfigured", "PaymentProviderSetting", setting.Id, request.CurrentUserId,
            afterJson: JsonSerializer.Serialize(new { setting.ProviderKey, setting.IsEnabled })));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceResult<object>.Ok(new { setting.ProviderKey, setting.IsEnabled, setting.IsConfigured });
    }
}
