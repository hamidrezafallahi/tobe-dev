namespace LanguageInstitute.Application.Common.Interfaces;

public interface IPaymentSettingsProtector
{
    string Protect(string settings);
    string Unprotect(string encryptedSettings);
}
