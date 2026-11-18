using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Infrastructure.Services.LiveKit;

/// <summary>
/// Commands the media bot (MediaBot/src/server.js). Each request is signed with HMAC-SHA256 over
/// "&lt;unix seconds&gt;.&lt;METHOD&gt;.&lt;path&gt;.&lt;body&gt;" keyed by the LiveKit API secret; the bot checks it
/// and the timestamp. The bot joins the room with a token minted here, so it needs no LiveKit key of its own.
/// </summary>
public sealed class MediaBotClient(
    HttpClient http,
    IOptions<MediaBotOptions> botOptions,
    IOptions<LiveKitOptions> liveKitOptions,
    ILiveKitTokenFactory tokens,
    TimeProvider clock,
    ILogger<MediaBotClient> logger) : IServerMediaPlayer
{
    public const string TimestampHeader = "X-MediaBot-Timestamp";
    public const string SignatureHeader = "X-MediaBot-Signature";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ServerMediaInfo?> StartAsync(int sessionId, string filePath, double position, bool playing, CancellationToken ct)
    {
        var settings = liveKitOptions.Value;
        var room = LiveKitNaming.RoomName(settings, sessionId);
        var token = tokens.CreateParticipantToken(
            room,
            LiveKitNaming.MediaBotIdentity(sessionId),
            new Dictionary<string, string> { [LiveKitNaming.RoleAttribute] = LiveKitNaming.MediaBotRole },
            LiveKitGrant.ForMediaBot());

        using var response = await PostAsync("/players/start", new { room, token = token.Token, file = filePath, position, playing }, ct);
        if (response is null)
            return null;
        try
        {
            var body = await response.Content.ReadFromJsonAsync<StartResponse>(Json, ct);
            return body is null ? null : new ServerMediaInfo(body.DurationSec, body.HasAudio, body.HasVideo);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            logger.LogWarning(ex, "Media bot answered /players/start for {Room} with an unreadable body.", room);
            return null;
        }
    }

    public async Task<bool> ControlAsync(int sessionId, string action, double position, CancellationToken ct)
    {
        using var response = await PostAsync("/players/command", new { room = Room(sessionId), action, position }, ct);
        return response is not null;
    }

    public async Task<bool> StopAsync(int sessionId, CancellationToken ct)
    {
        using var response = await PostAsync("/players/stop", new { room = Room(sessionId) }, ct);
        return response is not null;
    }

    private string Room(int sessionId) => LiveKitNaming.RoomName(liveKitOptions.Value, sessionId);

    /// <summary>The successful response, or null (logged) when the bot is away or refused.</summary>
    private async Task<HttpResponseMessage?> PostAsync(string path, object payload, CancellationToken ct)
    {
        var baseUrl = botOptions.Value.Url.TrimEnd('/');
        var body = JsonSerializer.Serialize(payload, Json);
        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl + path)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(TimestampHeader, timestamp);
        request.Headers.Add(SignatureHeader, Sign(liveKitOptions.Value.ApiSecret, timestamp, "POST", path, body));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(botOptions.Value.TimeoutSeconds, 3, 120)));
        try
        {
            var response = await http.SendAsync(request, timeout.Token);
            if (response.IsSuccessStatusCode)
                return response;
            var detail = await response.Content.ReadAsStringAsync(CancellationToken.None);
            logger.LogWarning("Media bot {Path} answered {Status}: {Detail}", path, (int)response.StatusCode, Truncate(detail));
            response.Dispose();
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning("Media bot {Path} unreachable: {Error}", path, ex.Message);
            return null;
        }
    }

    public static string Sign(string secret, string timestamp, string method, string path, string body)
    {
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{method.ToUpperInvariant()}.{path}.{body}"));
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    private static string Truncate(string s) => s.Length <= 300 ? s : s[..300];

    private sealed record StartResponse(double? DurationSec, bool HasAudio, bool HasVideo);
}
