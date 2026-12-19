using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using LanguageInstitute.Application.Common.Interfaces;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>Wire contract: https://kartik.club/docs (web API v1).</summary>
public sealed class KartikPaymentProvider(HttpClient client, IHostEnvironment environment) : IPaymentProvider
{
    public string Key => "kartik";
    public async Task<bool> CheckAsync(string credentials, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://panel.kartik.club/api/web/v1/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credentials);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return false;
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement.GetProperty("canCreatePayments").GetBoolean()
            && (!environment.IsProduction() || doc.RootElement.GetProperty("key").GetProperty("mode").GetString() == "live");
    }
    public Task<ProviderPayment> CreateAsync(string credentials, string orderId, decimal amountRial, string callbackUrl, CancellationToken ct)
        => SendAsync(credentials, "payments", new { orderId, amountRial, callbackUrl, feePayer = "merchant" }, ct);
    public Task<ProviderPayment> VerifyAsync(string credentials, string reference, string orderId, decimal amountRial, CancellationToken ct)
        => SendAsync(credentials, $"payments/{Uri.EscapeDataString(reference)}/verify", new { orderId, amountRial }, ct);
    public Task<ProviderPayment> ReadAsync(string credentials, string reference, CancellationToken ct)
        => SendAsync(credentials, $"payments/{Uri.EscapeDataString(reference)}", null, ct);

    private async Task<ProviderPayment> SendAsync(string key, string path, object? body, CancellationToken ct)
    {
        if (environment.IsProduction() && !key.StartsWith("kartik_live_", StringComparison.Ordinal))
            throw new InvalidOperationException("Production requires live Kartik credentials.");
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, "https://panel.kartik.club/api/web/v1/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        if (body != null) request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Kartik returned HTTP {(int)response.StatusCode}.");
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;
        var p = root.GetProperty("payment");
        if (environment.IsProduction() && p.GetProperty("test").GetBoolean())
            throw new InvalidOperationException("Test payments cannot settle in production.");
        return new(p.GetProperty("id").GetString()!, p.GetProperty("orderId").GetString()!,
            p.GetProperty("priceToman").GetDecimal() * 10, p.GetProperty("amountRial").GetDecimal(),
            p.GetProperty("status").GetString()!, p.GetProperty("payUrl").GetString()!,
            p.GetProperty("expiresAt").GetDateTime(), p.GetProperty("test").GetBoolean(),
            root.TryGetProperty("verified", out var verified) && verified.GetBoolean());
    }
}
