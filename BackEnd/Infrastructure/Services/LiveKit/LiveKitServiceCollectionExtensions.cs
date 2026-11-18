using Common;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.LiveSessions;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LanguageInstitute.Infrastructure.Services.LiveKit;

public static class LiveKitServiceCollectionExtensions
{
    /// <summary>
    /// Classroom media provider switch (Media:Provider) and the LiveKit pieces behind it. Safe to register
    /// with LiveKit unconfigured: the provider then resolves to the legacy mesh and every sync is a no-op.
    /// </summary>
    public static IServiceCollection AddLiveKitMedia(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MediaOptions>(configuration.GetSection(MediaOptions.SectionName));
        services.Configure<LiveKitOptions>(configuration.GetSection(LiveKitOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMediaProviderResolver, MediaProviderResolver>();
        services.AddSingleton<LiveKitTokenFactory>();
        services.AddSingleton<ILiveKitTokenFactory>(sp => sp.GetRequiredService<LiveKitTokenFactory>());
        services.AddHttpClient<ILiveKitRoomService, LiveKitRoomServiceClient>(client =>
            client.Timeout = TimeSpan.FromSeconds(5));
        services.AddScoped<LiveKitPermissionSync>();

        // Shared class files on the server (Media:SharedPlayback=server); client playback when it is not usable.
        services.Configure<MediaBotOptions>(configuration.GetSection(MediaBotOptions.SectionName));
        services.AddSingleton<ISharedPlaybackResolver, SharedPlaybackResolver>();
        services.AddHttpClient<IServerMediaPlayer, MediaBotClient>(client =>
            client.Timeout = Timeout.InfiniteTimeSpan);

        services.AddTransient<
            IPipelineBehavior<SetParticipantMediaCommand, ServiceResult<LiveSessionParticipantDto>>,
            LiveKitSetMediaSyncBehavior>();
        services.AddTransient<
            IPipelineBehavior<KickParticipantCommand, ServiceResult<object>>,
            LiveKitKickSyncBehavior>();
        services.AddTransient<
            IPipelineBehavior<CloseLiveSessionCommand, ServiceResult<LiveSessionDto>>,
            LiveKitCloseSyncBehavior>();
        return services;
    }
}
