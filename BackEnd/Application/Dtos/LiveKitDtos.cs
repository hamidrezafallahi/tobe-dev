namespace LanguageInstitute.Application.Dtos;

/// <summary>Media transport the classroom client should use: "legacy" (mesh) or "livekit" (SFU).</summary>
public record MediaProviderDto(string Provider);

/// <summary>
/// Everything the browser needs to join the LiveKit room of one live session. The token is short-lived and
/// carries only the rights the classroom rules allow; the API secret that signed it never leaves the server.
/// </summary>
public record LiveKitConnectionDto(
    string ServerUrl,
    string Token,
    string RoomName,
    string Identity,
    DateTime ExpiresAtUtc,
    bool CanPublish,
    IReadOnlyList<string> CanPublishSources);
