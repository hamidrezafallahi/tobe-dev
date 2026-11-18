using System.Security.Cryptography;
using System.Text;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Common.LiveKit;

/// <summary>LiveKit track source names, as they appear in a token's canPublishSources.</summary>
public static class LiveKitTrackSource
{
    public const string Camera = "camera";
    public const string Microphone = "microphone";
    public const string ScreenShare = "screen_share";
    public const string ScreenShareAudio = "screen_share_audio";
}

/// <summary>What one participant may do in the LiveKit room. Chat, board and moderation stay on SignalR, so no data or admin rights.</summary>
public sealed record LiveKitGrant(bool CanPublish, IReadOnlyList<string> CanPublishSources)
{
    public bool CanSubscribe => true;
    public bool CanPublishData => false;

    /// <summary>
    /// Mirrors the classroom rules: the teacher (and the roles the classroom UI treats as moderators) publish
    /// microphone, camera and screen; a student or guest publishes only what the teacher granted
    /// (LiveSessionParticipant.HasAudio / HasVideo).
    /// </summary>
    public static LiveKitGrant For(bool moderator, bool hasAudio, bool hasVideo)
    {
        if (moderator)
            return new LiveKitGrant(true, [LiveKitTrackSource.Microphone, LiveKitTrackSource.Camera, LiveKitTrackSource.ScreenShare]);

        var sources = new List<string>(2);
        if (hasAudio) sources.Add(LiveKitTrackSource.Microphone);
        if (hasVideo) sources.Add(LiveKitTrackSource.Camera);
        return new LiveKitGrant(sources.Count > 0, sources);
    }

    /// <summary>The media bot publishes the shared file only: its picture as screen share, its sound as screen-share audio.</summary>
    public static LiveKitGrant ForMediaBot() =>
        new(true, [LiveKitTrackSource.ScreenShare, LiveKitTrackSource.ScreenShareAudio]);
}

public sealed record LiveKitParticipantToken(string Token, DateTime ExpiresAtUtc);

/// <summary>Signs LiveKit access tokens with the server-side API secret.</summary>
public interface ILiveKitTokenFactory
{
    LiveKitParticipantToken CreateParticipantToken(
        string room,
        string identity,
        IReadOnlyDictionary<string, string> attributes,
        LiveKitGrant grant);
}

/// <summary>Server-to-server LiveKit room calls. Every method returns false instead of throwing: media sync never fails a class action.</summary>
public interface ILiveKitRoomService
{
    Task<bool> UpdateParticipantAsync(string room, string identity, LiveKitGrant grant, CancellationToken ct);
    Task<bool> RemoveParticipantAsync(string room, string identity, CancellationToken ct);
    Task<bool> DeleteRoomAsync(string room, CancellationToken ct);
}

/// <summary>The media provider in effect: livekit only when it was asked for and its settings are usable.</summary>
public interface IMediaProviderResolver
{
    string Current { get; }
    bool LiveKitEnabled { get; }
}

public sealed class MediaProviderResolver : IMediaProviderResolver
{
    public MediaProviderResolver(
        IOptions<MediaOptions> media,
        IOptions<LiveKitOptions> liveKit,
        ILogger<MediaProviderResolver> logger)
    {
        var requested = (media.Value.Provider ?? string.Empty).Trim().ToLowerInvariant();
        if (requested != MediaOptions.LiveKit)
        {
            if (requested is not ("" or MediaOptions.Legacy))
                logger.LogWarning("Media:Provider '{Provider}' is unknown; using the legacy mesh.", requested);
            Current = MediaOptions.Legacy;
            return;
        }

        var problems = LiveKitSettings.Problems(liveKit.Value);
        if (problems.Count > 0)
        {
            // Fail safe: a half-configured LiveKit must not leave classes without audio.
            logger.LogError(
                "Media:Provider is livekit but LiveKit settings are not usable ({Problems}); using the legacy mesh.",
                string.Join("; ", problems));
            Current = MediaOptions.Legacy;
            return;
        }

        Current = MediaOptions.LiveKit;
        logger.LogInformation("Classroom media provider: livekit ({Url}).", liveKit.Value.Url);
    }

    public string Current { get; }

    public bool LiveKitEnabled => Current == MediaOptions.LiveKit;
}

/// <summary>What the media bot found in a file it started playing.</summary>
public sealed record ServerMediaInfo(double? DurationSec, bool HasAudio, bool HasVideo);

/// <summary>
/// Plays a class's shared file on the server, into its LiveKit room (Media__SharedPlayback=server). Every method
/// reports failure instead of throwing: the hub then keeps the file on browser playback.
/// </summary>
public interface IServerMediaPlayer
{
    /// <summary>Joins the room and loads the file at <paramref name="position"/>; null when the bot could not.</summary>
    Task<ServerMediaInfo?> StartAsync(int sessionId, string filePath, double position, bool playing, CancellationToken ct);

    /// <summary>play, pause or seek, mirrored from the teacher.</summary>
    Task<bool> ControlAsync(int sessionId, string action, double position, CancellationToken ct);

    Task<bool> StopAsync(int sessionId, CancellationToken ct);
}

/// <summary>
/// Where the teacher's shared file plays: <c>client</c> (every browser loads it) or <c>server</c> (the media bot).
/// Server only when asked for, LiveKit is the provider, and the bot has an address; otherwise client, so a
/// half-configured server playback never leaves a class without its file.
/// </summary>
public interface ISharedPlaybackResolver
{
    string Current { get; }
    bool ServerPlayback { get; }
}

public sealed class SharedPlaybackResolver : ISharedPlaybackResolver
{
    public SharedPlaybackResolver(
        IOptions<MediaOptions> media,
        IOptions<MediaBotOptions> bot,
        IMediaProviderResolver provider,
        ILogger<SharedPlaybackResolver> logger)
    {
        var requested = (media.Value.SharedPlayback ?? string.Empty).Trim().ToLowerInvariant();
        Current = MediaOptions.PlaybackClient;
        if (requested != MediaOptions.PlaybackServer)
        {
            if (requested is not ("" or MediaOptions.PlaybackClient))
                logger.LogWarning("Media:SharedPlayback '{Mode}' is unknown; files play in the browser.", requested);
            return;
        }
        if (!provider.LiveKitEnabled)
        {
            logger.LogError("Media:SharedPlayback is server but LiveKit is not the media provider; files play in the browser.");
            return;
        }
        if (!Uri.TryCreate(bot.Value.Url, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))
        {
            logger.LogError("Media:SharedPlayback is server but MediaBot:Url is not an http(s) URL; files play in the browser.");
            return;
        }
        Current = MediaOptions.PlaybackServer;
        logger.LogInformation("Shared class files play on the server (media bot {Url}).", url);
    }

    public string Current { get; }

    public bool ServerPlayback => Current == MediaOptions.PlaybackServer;
}

public static class LiveKitSettings
{
    public static IReadOnlyList<string> Problems(LiveKitOptions options)
    {
        var problems = new List<string>();
        if (!Uri.TryCreate(options.Url, UriKind.Absolute, out var url) || url.Scheme is not ("ws" or "wss"))
            problems.Add("LiveKit:Url must be a ws:// or wss:// URL");
        if (!string.IsNullOrWhiteSpace(options.ApiUrl)
            && (!Uri.TryCreate(options.ApiUrl, UriKind.Absolute, out var api) || api.Scheme is not ("http" or "https")))
            problems.Add("LiveKit:ApiUrl must be an http:// or https:// URL");
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            problems.Add("LiveKit:ApiKey is empty");
        if ((options.ApiSecret ?? string.Empty).Length < LiveKitOptions.MinSecretLength)
            problems.Add($"LiveKit:ApiSecret must be at least {LiveKitOptions.MinSecretLength} characters");
        return problems;
    }

    /// <summary>Token lifetime, kept between 1 and 60 minutes whatever the config says.</summary>
    public static TimeSpan TokenTtl(LiveKitOptions options) =>
        TimeSpan.FromMinutes(Math.Clamp(options.TokenTtlMinutes, 1, 60));

    /// <summary>Base address for server API calls: ApiUrl, or the public URL with an http scheme.</summary>
    public static Uri ApiBase(LiveKitOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.ApiUrl))
            return new Uri(options.ApiUrl.TrimEnd('/') + "/");
        var builder = new UriBuilder(options.Url) { Path = "/" };
        builder.Scheme = builder.Scheme == "wss" ? "https" : "http";
        builder.Port = builder.Uri.IsDefaultPort ? -1 : builder.Port;
        return builder.Uri;
    }
}

/// <summary>
/// Room and participant names. Neither carries a name or an email: the room is the live-session id, and the
/// identity is a keyed hash of (session, user), so the same user always gets the same identity in a session
/// (a reload or second tab replaces the old connection instead of adding a duplicate) but it cannot be
/// turned back into a user id without the server secret.
/// </summary>
public static class LiveKitNaming
{
    public static string RoomName(LiveKitOptions options, int sessionId)
    {
        var prefix = string.IsNullOrWhiteSpace(options.RoomPrefix) ? "tobe" : options.RoomPrefix.Trim();
        return $"{prefix}-ls-{sessionId}";
    }

    public static string ParticipantIdentity(LiveKitOptions options, int sessionId, int userId)
    {
        var key = Encoding.UTF8.GetBytes(options.ApiSecret);
        var hash = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"tobe-livekit-identity:{sessionId}:{userId}"));
        return "p_" + Convert.ToBase64String(hash, 0, 16).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>The media bot's identity in a session's room; one per room, so a new file replaces the old player.</summary>
    public static string MediaBotIdentity(int sessionId) => $"media_{sessionId}";

    /// <summary>Participant attribute the classroom uses to recognise the media bot (it has no "uid").</summary>
    public const string RoleAttribute = "role";
    public const string MediaBotRole = "media";

    /// <summary>
    /// Same rule as the classroom UI's moderator check: the session or class teacher, a director or developer,
    /// or a Teacher account. These publish freely; everyone else needs the teacher's per-student grant.
    /// </summary>
    public static bool IsModerator(LiveSession session, int userId, string? role) =>
        session.TeacherUserId == userId
        || session.Class?.TeacherUserId == userId
        || RoleNames.HasDirectorAccess(role)
        || string.Equals(role, RoleNames.Teacher, StringComparison.OrdinalIgnoreCase);
}
