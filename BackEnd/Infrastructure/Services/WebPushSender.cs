using System.Net;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>Sends an encrypted message to a browser's push service, signed with this site's VAPID pair.</summary>
public sealed class WebPushSender : IPushSender
{
    private readonly PushServiceClient _client;
    private readonly WebPushOptions _options;
    private readonly ILogger<WebPushSender> _logger;

    public WebPushSender(HttpClient http, IOptions<WebPushOptions> options, ILogger<WebPushSender> logger)
    {
        _options = options.Value;
        _logger = logger;
        http.Timeout = TimeSpan.FromSeconds(15);
        _client = new PushServiceClient(http)
        {
            DefaultAuthentication = new VapidAuthentication(_options.PublicKey!, _options.PrivateKey!)
            {
                Subject = _options.Subject
            }
        };
    }

    public bool Enabled => true;

    public string? PublicKey => _options.PublicKey;

    public async Task<PushSendResult> SendAsync(PushTarget target, string payloadJson, CancellationToken cancellationToken)
    {
        var subscription = new PushSubscription { Endpoint = target.Endpoint };
        subscription.SetKey(PushEncryptionKeyName.P256DH, target.P256dh);
        subscription.SetKey(PushEncryptionKeyName.Auth, target.Auth);
        var message = new PushMessage(payloadJson)
        {
            TimeToLive = _options.TimeToLiveSeconds,
            Urgency = PushMessageUrgency.High
        };

        try
        {
            await _client.RequestPushMessageDeliveryAsync(subscription, message, cancellationToken);
            return PushSendResult.Delivered;
        }
        catch (PushServiceClientException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return PushSendResult.Gone;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Push to {Host} failed.", new Uri(target.Endpoint).Host);
            return PushSendResult.Failed;
        }
    }
}

public sealed class NullPushSender : IPushSender
{
    public bool Enabled => false;

    public string? PublicKey => null;

    public Task<PushSendResult> SendAsync(PushTarget target, string payloadJson, CancellationToken cancellationToken) =>
        Task.FromResult(PushSendResult.Failed);
}
