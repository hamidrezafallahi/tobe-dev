using System.Security.Cryptography;
using System.Text;
using LanguageInstitute.Application.Common.Interfaces;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class KartikWebhookAuthenticator : IPaymentWebhookAuthenticator
{
    public bool IsValid(string secret, string signature, string rawBody)
    {
        string? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in signature.Split(','))
        {
            var pair = part.Trim().Split('=', 2);
            if (pair.Length != 2) continue;
            if (pair[0] == "t") timestamp = pair[1];
            if (pair[0] == "v1") signatures.Add(pair[1]);
        }
        if (string.IsNullOrEmpty(secret) || !long.TryParse(timestamp, out var seconds)
            || Math.Abs((decimal)DateTimeOffset.UtcNow.ToUnixTimeSeconds() - seconds) > 300) return false;
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(timestamp + "." + rawBody));
        foreach (var candidate in signatures)
        {
            try { if (CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(candidate))) return true; }
            catch (FormatException) { }
        }
        return false;
    }
}
