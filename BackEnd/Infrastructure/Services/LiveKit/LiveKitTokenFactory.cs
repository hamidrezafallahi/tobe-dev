using System.Text;
using System.Text.Json;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LanguageInstitute.Infrastructure.Services.LiveKit;

/// <summary>
/// LiveKit access tokens: an HS256 JWT signed with the API secret, issuer = API key, subject = participant
/// identity, and the rights in a "video" claim (LiveKit's VideoGrant). LiveKit treats a missing
/// canPublish/canSubscribe/canPublishData as "allowed", so every right is written out explicitly.
/// </summary>
public sealed class LiveKitTokenFactory(IOptions<LiveKitOptions> options, TimeProvider clock) : ILiveKitTokenFactory
{
    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };

    public LiveKitParticipantToken CreateParticipantToken(
        string room,
        string identity,
        IReadOnlyDictionary<string, string> attributes,
        LiveKitGrant grant)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.Add(LiveKitSettings.TokenTtl(settings));
        var video = new Dictionary<string, object>
        {
            ["roomJoin"] = true,
            ["room"] = room,
            ["canPublish"] = grant.CanPublish,
            ["canSubscribe"] = grant.CanSubscribe,
            ["canPublishData"] = grant.CanPublishData,
            // The uid attribute maps tracks to roster tiles; letting a client rewrite it would let it pose as someone else.
            ["canUpdateOwnMetadata"] = false,
        };
        if (grant.CanPublish)
            video["canPublishSources"] = grant.CanPublishSources;

        var payload = new Dictionary<string, object>
        {
            ["iss"] = settings.ApiKey,
            ["sub"] = identity,
            ["jti"] = Guid.NewGuid().ToString("N"),
            ["nbf"] = ToUnix(now),
            ["exp"] = ToUnix(expires),
            ["video"] = video,
        };
        if (attributes.Count > 0)
            payload["attributes"] = attributes;

        return new LiveKitParticipantToken(Sign(settings, payload), expires);
    }

    /// <summary>Short-lived admin token for one server-to-server room call.</summary>
    internal string CreateRoomAdminToken(string room)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var payload = new Dictionary<string, object>
        {
            ["iss"] = settings.ApiKey,
            ["nbf"] = ToUnix(now),
            ["exp"] = ToUnix(now.AddMinutes(1)),
            ["video"] = new Dictionary<string, object>
            {
                ["room"] = room,
                ["roomAdmin"] = true,
                ["roomCreate"] = true,
            },
        };
        return Sign(settings, payload);
    }

    private static string Sign(LiveKitOptions settings, Dictionary<string, object> payload)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.ApiSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        return Handler.CreateToken(JsonSerializer.Serialize(payload), credentials);
    }

    private static long ToUnix(DateTime utc) => new DateTimeOffset(utc, TimeSpan.Zero).ToUnixTimeSeconds();
}
