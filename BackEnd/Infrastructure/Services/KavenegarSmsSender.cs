using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>
/// Kavenegar REST sender: POST {BaseUrl}/{ApiKey}/sms/send.json (receptor, message, sender).
/// Errors are logged and returned, never thrown, so a failed SMS never loses the saved request.
/// </summary>
public class KavenegarSmsSender(
    HttpClient http,
    IOptions<SmsOptions> options,
    ILogger<KavenegarSmsSender> logger) : ISmsSender
{
    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        var sms = options.Value;
        if (!sms.Enabled)
            return SmsSendResult.Off();
        if (string.IsNullOrWhiteSpace(sms.ApiKey))
            return SmsSendResult.Fail("The SMS service is not configured.");

        var receptors = message.Receptors.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct().ToList();
        if (receptors.Count == 0)
            return SmsSendResult.Fail("The SMS service is not configured.");

        var form = new Dictionary<string, string>
        {
            ["receptor"] = string.Join(',', receptors),
            ["message"] = message.Text
        };
        if (!string.IsNullOrWhiteSpace(sms.Sender))
            form["sender"] = sms.Sender.Trim();

        var url = $"{sms.BaseUrl.TrimEnd('/')}/{Uri.EscapeDataString(sms.ApiKey.Trim())}/sms/send.json";

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(sms.TimeoutSeconds, 2, 60)));
            using var content = new FormUrlEncodedContent(form);
            using var response = await http.PostAsync(url, content, timeout.Token);
            var body = await response.Content.ReadAsStringAsync(timeout.Token);

            var (status, text) = ParseReturn(body);
            if (response.IsSuccessStatusCode && status == 200)
                return SmsSendResult.Sent();

            var error = $"Kavenegar {(int)response.StatusCode}/{status?.ToString() ?? "-"}: {text ?? "unknown error"}";
            logger.LogWarning("SMS send failed: {Error}", error);
            return SmsSendResult.Fail("The SMS provider refused the message.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            logger.LogWarning(ex, "SMS send failed (network/timeout)");
            return SmsSendResult.Fail("The SMS provider could not be reached.");
        }
    }

    internal static (int? Status, string? Message) ParseReturn(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("return", out var ret))
            {
                int? status = ret.TryGetProperty("status", out var s) && s.TryGetInt32(out var code) ? code : null;
                string? text = ret.TryGetProperty("message", out var m) ? m.GetString() : null;
                return (status, text);
            }
        }
        catch (JsonException)
        {
            // fall through
        }
        return (null, body.Length > 200 ? body[..200] : body);
    }
}

/// <summary>No-op sender when SMS is disabled (local dev / tests).</summary>
public class NullSmsSender : ISmsSender
{
    public Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
        => Task.FromResult(SmsSendResult.Off());
}
