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
