using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.8 — manual receipt against an invoice (P055). No hard delete.</summary>
public class PaymentRecord : BaseEntity
{
    public const int ReferenceMaxLength = 80;

    private PaymentRecord() { }

    public int InvoiceId { get; private set; }
    public Invoice Invoice { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public DateTime PaidAt { get; private set; }
    public PaymentMethod Method { get; private set; }
    public string? ReferenceCode { get; private set; }
    public int ReceivedByUserId { get; private set; }
    public User ReceivedBy { get; private set; } = null!;
    public string? GatewayAuthority { get; private set; }

    internal static PaymentRecord CreateManual(
        decimal amount,
        PaymentMethod method,
        int receivedByUserId,
        string? referenceCode,
        DateTime paidAt,
        int? currentUserId)
    {
        if (amount <= 0)
            throw new DomainException("Payment amount must be greater than zero.");
        if (method == PaymentMethod.OnlineGateway)
            throw new DomainException("Online gateway payments are not enabled.");
        if (method is not (PaymentMethod.Cash or PaymentMethod.Card or PaymentMethod.Transfer))
            throw new DomainException("Payment method must be Cash, Card, or Transfer.");
        if (receivedByUserId <= 0)
            throw new DomainException("Received-by user is required.");

        var reference = string.IsNullOrWhiteSpace(referenceCode) ? null : referenceCode.Trim();
        if (reference is { Length: > ReferenceMaxLength })
            throw new DomainException($"Reference cannot exceed {ReferenceMaxLength} characters.");

        var row = new PaymentRecord
        {
            Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero),
            Method = method,
            ReceivedByUserId = receivedByUserId,
            ReferenceCode = reference,
            PaidAt = paidAt.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(paidAt, DateTimeKind.Utc)
                : paidAt.ToUniversalTime()
        };
        row.MarkCreated(currentUserId);
        return row;
    }

    internal static PaymentRecord CreateOnlineGateway(
        decimal amount,
        string authority,
        int receivedByUserId,
        DateTime paidAt,
        int? currentUserId)
    {
        if (amount <= 0)
            throw new DomainException("Payment amount must be greater than zero.");
        if (receivedByUserId <= 0)
            throw new DomainException("Received-by user is required.");
        if (string.IsNullOrWhiteSpace(authority))
            throw new DomainException("Gateway authority is required.");

        var auth = authority.Trim();
        if (auth.Length > 100)
            throw new DomainException("Gateway authority is too long.");

        var row = new PaymentRecord
        {
            Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero),
            Method = PaymentMethod.OnlineGateway,
            ReceivedByUserId = receivedByUserId,
            GatewayAuthority = auth,
            ReferenceCode = auth.Length <= ReferenceMaxLength ? auth : auth[..ReferenceMaxLength],
            PaidAt = paidAt.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(paidAt, DateTimeKind.Utc)
                : paidAt.ToUniversalTime()
        };
        row.MarkCreated(currentUserId);
        return row;
    }
}
