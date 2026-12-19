namespace LanguageInstitute.Application.Common.Interfaces;

public record ProviderPayment(string Reference, string OrderId, decimal PriceRial, decimal PayableRial,
    string Status, string PayUrl, DateTime ExpiresAt, bool Test, bool Verified);

public interface IPaymentProvider
{
    string Key { get; }
    Task<bool> CheckAsync(string credentials, CancellationToken ct);
    Task<ProviderPayment> ReadAsync(string credentials, string reference, CancellationToken ct);
    Task<ProviderPayment> CreateAsync(string credentials, string orderId, decimal amountRial, string callbackUrl, CancellationToken ct);
    Task<ProviderPayment> VerifyAsync(string credentials, string reference, string orderId, decimal amountRial, CancellationToken ct);
}

public interface IPaymentWebhookAuthenticator
{
    bool IsValid(string secret, string signature, string rawBody);
}
