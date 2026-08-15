using FluentValidation;
using LanguageInstitute.Application.Common.SessionQuality;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace LanguageInstitute.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        services.AddSingleton<ISessionQualityStore, SessionQualityStore>();
        return services;
    }
}
