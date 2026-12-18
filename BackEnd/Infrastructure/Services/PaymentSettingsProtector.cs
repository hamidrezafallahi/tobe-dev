using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class PaymentSettingsProtector(IDataProtectionProvider provider) : IPaymentSettingsProtector
{
    private readonly IDataProtector protector = provider.CreateProtector("TOBE.PaymentProviderSettings.v1");
    public string Protect(string settings) => protector.Protect(settings);
    public string Unprotect(string encryptedSettings) => protector.Unprotect(encryptedSettings);
}
