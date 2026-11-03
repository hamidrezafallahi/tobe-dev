namespace LanguageInstitute.Application.Common.Settings;

/// <summary>
/// Which media transport the live classroom uses. <c>legacy</c> is the browser-to-browser WebRTC mesh
/// (SignalR signaling + coturn); <c>livekit</c> sends audio/video through the self-hosted LiveKit SFU.
/// Read by the client before it joins a class, so switching back is a backend env change, not a new frontend image.
/// </summary>
public class MediaOptions
{
    public const string SectionName = "Media";

    public const string Legacy = "legacy";
    public const string LiveKit = "livekit";

    /// <summary>Media__Provider: legacy (default) or livekit.</summary>
    public string Provider { get; set; } = Legacy;
}

/// <summary>
/// LiveKit SFU connection. The API secret stays on the server: it signs participant tokens and
/// server-to-server room calls, and is never returned to the browser.
/// </summary>
public class LiveKitOptions
{
    public const string SectionName = "LiveKit";

    /// <summary>Shortest API secret accepted. LiveKit and HS256 both want at least 256 bits.</summary>
    public const int MinSecretLength = 32;

    /// <summary>Public signaling URL the browser connects to, e.g. wss://livekit.example.com.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Server-to-server URL of the LiveKit API (Twirp), e.g. http://livekit:7880 on the Docker network.
    /// Empty: derived from <see cref="Url"/> (wss → https, ws → http).
    /// </summary>
    public string ApiUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiSecret { get; set; } = string.Empty;

    /// <summary>
    /// Lifetime of a participant join token. It only has to cover the connect; once connected, LiveKit
    /// refreshes the token itself. Short keeps a token taken from a kicked user's browser useless soon.
    /// </summary>
    public int TokenTtlMinutes { get; set; } = 10;

    /// <summary>Prefix of room names, so one LiveKit server could host more than one environment.</summary>
    public string RoomPrefix { get; set; } = "tobe";
}
