using System.Security.Cryptography;
using System.Text;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Services;
using Xunit;
using Microsoft.AspNetCore.DataProtection;

namespace LanguageInstitute.Tests;

public class PaymentSettlementInvariantTests
{
    [Fact]
    public void Provider_credentials_are_encrypted_and_tampering_is_rejected()
    {
        var provider = new EphemeralDataProtectionProvider();
        var protector = new PaymentSettingsProtector(provider);
        const string secret = "kartik_test_fixture_secret";
        var ciphertext = protector.Protect(secret);
        Assert.DoesNotContain(secret, ciphertext);
        Assert.Equal(secret, new PaymentSettingsProtector(provider).Unprotect(ciphertext));
        Assert.Throws<CryptographicException>(() => protector.Unprotect(ciphertext[..^8] + "tampered"));
    }
    [Fact]
    public void Settlement_requires_initiation_and_matching_reference_and_is_idempotent()
    {
        var transaction = PaymentTransaction.Start(1, 1, "kartik", "order-1", 10000, "IRR");
        Assert.Throws<DomainException>(() => transaction.MarkSettled("reference"));
        transaction.MarkInitiated("reference");
        Assert.Throws<DomainException>(() => transaction.MarkSettled("other-reference"));
        Assert.True(transaction.MarkSettled("reference"));
        Assert.False(transaction.MarkSettled("reference"));
        var failed = PaymentTransaction.Start(1, 2, "kartik", "order-2", 10000, "IRR");
        failed.MarkInitiated("reference-2"); failed.MarkFailed("declined");
        Assert.Throws<DomainException>(() => failed.MarkSettled("reference-2"));
    }

    [Fact]
    public void Webhook_signature_binds_raw_body_and_rejects_stale_events()
    {
        var verifier = new KartikWebhookAuthenticator();
        const string secret = "whsec_fixture";
        const string body = "{\"type\":\"payment.paid\"}";
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string Header(long t) => $"t={t},v1=" + Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{t}.{body}")));
        Assert.True(verifier.IsValid(secret, Header(timestamp), body));
        Assert.False(verifier.IsValid(secret, Header(timestamp), body + " "));
        Assert.False(verifier.IsValid(secret, Header(timestamp - 301), body));
    }
}
