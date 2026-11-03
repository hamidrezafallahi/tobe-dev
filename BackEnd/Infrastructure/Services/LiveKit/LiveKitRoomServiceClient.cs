using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Infrastructure.Services.LiveKit;

/// <summary>
/// LiveKit RoomService over Twirp/JSON (POST /twirp/livekit.RoomService/&lt;Method&gt;), authorised by a
/// one-minute room-admin token. Failures are logged and reported as false: the classroom action that
/// triggered the call has already succeeded and must not be undone by the media server being away.
/// </summary>
public sealed class LiveKitRoomServiceClient(
    HttpClient http,
    IOptions<LiveKitOptions> options,
    LiveKitTokenFactory tokens,
    ILogger<LiveKitRoomServiceClient> logger) : ILiveKitRoomService
{
    private static readonly Dictionary<string, string> SourceEnum = new()
    {
        [LiveKitTrackSource.Camera] = "CAMERA",
        [LiveKitTrackSource.Microphone] = "MICROPHONE",
        [LiveKitTrackSource.ScreenShare] = "SCREEN_SHARE",
    };

    public Task<bool> UpdateParticipantAsync(string room, string identity, LiveKitGrant grant, CancellationToken ct)
        => CallAsync("UpdateParticipant", room, new
        {
            room,
            identity,
            permission = new
            {
                canSubscribe = grant.CanSubscribe,
                canPublish = grant.CanPublish,
                canPublishData = grant.CanPublishData,
                canPublishSources = grant.CanPublish
                    ? grant.CanPublishSources.Select(s => SourceEnum[s]).ToArray()
                    : [],
                canUpdateMetadata = false,
            },
        }, ct);

    public Task<bool> RemoveParticipantAsync(string room, string identity, CancellationToken ct)
        => CallAsync("RemoveParticipant", room, new { room, identity }, ct);

    public Task<bool> DeleteRoomAsync(string room, CancellationToken ct)
        => CallAsync("DeleteRoom", room, new { room }, ct);

    private async Task<bool> CallAsync(string method, string room, object body, CancellationToken ct)
    {
        try
        {
            var url = new Uri(LiveKitSettings.ApiBase(options.Value), $"twirp/livekit.RoomService/{method}");
            using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateRoomAdminToken(room));
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                return true;
            // Not in the room (never connected, already left) or no such room: nothing to change.
            if (response.StatusCode == HttpStatusCode.NotFound)
                return false;
            logger.LogWarning(
                "LiveKit {Method} for room {Room} failed: {Status} {Body}",
                method, room, (int)response.StatusCode, await ReadShortAsync(response, ct));
            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            logger.LogWarning(ex, "LiveKit {Method} for room {Room} could not reach the server.", method, room);
            return false;
        }
    }

    private static async Task<string> ReadShortAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        return text.Length <= 300 ? text : text[..300];
    }
}
