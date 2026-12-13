using FluentValidation;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.SessionQuality;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace LanguageInstitute.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ProgramCutoverBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddOptions<LanguageInstitute.Application.Common.Settings.ProgramCutoverOptions>();
        services.AddValidatorsFromAssembly(assembly);
        services.AddSingleton<ISessionQualityStore, SessionQualityStore>();
        services.AddScoped<LanguageInstitute.Application.Features.Notifications.UserNotifier>();
        services.AddScoped<LanguageInstitute.Application.Features.Notifications.NotificationSweeps>();
        return services;
    }
}
