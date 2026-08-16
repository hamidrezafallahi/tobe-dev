using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageInstitute.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection"));
            options.ConfigureWarnings(w =>
                w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IAuditLogWriter, AuditLogWriter>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IPasswordHasherService, PasswordHasherService>();
        services.AddScoped<ISubmissionFileStore, LocalSubmissionFileStore>();
        services.AddSingleton<IReceiptPdfGenerator, QuestReceiptPdfGenerator>();
        services.AddSingleton<IInvoicePdfGenerator, QuestInvoicePdfGenerator>();
        services.AddSingleton<ICertificatePdfGenerator, QuestCertificatePdfGenerator>();

        services.Configure<BillingOptions>(configuration.GetSection(BillingOptions.SectionName));
        services.Configure<CertificateOptions>(configuration.GetSection(CertificateOptions.SectionName));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.Configure<RateLimitingOptions>(configuration.GetSection(RateLimitingOptions.SectionName));
        services.Configure<InstituteOptions>(configuration.GetSection(InstituteOptions.SectionName));
        var smtpEnabled = configuration.GetValue<bool>($"{SmtpOptions.SectionName}:Enabled");
        if (smtpEnabled)
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        else
            services.AddScoped<IEmailSender, NullEmailSender>();

        return services;
    }
}
