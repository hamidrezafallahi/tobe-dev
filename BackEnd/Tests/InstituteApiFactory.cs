using Api;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageInstitute.Tests;

public class InstituteApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(
        Path.GetTempPath(),
        $"li-w0-{Guid.NewGuid():N}.sqlite");

    public FakeEmailSender EmailSender { get; } = new();

    public FakeSmsSender SmsSender { get; } = new();

    protected virtual IReadOnlyDictionary<string, string?> ExtraConfig =>
        new Dictionary<string, string?>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        foreach (var kv in ExtraConfig)
            builder.UseSetting(kv.Key, kv.Value ?? "");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["Smtp:Enabled"] = "true",
                ["Identity:AllowUnverifiedPublicRegistration"] = "true", // exercise explicit opt-in in disposable tests
                ["Smtp:SiteUrl"] = "http://localhost:8088",
                ["Billing:ActivateOnPay"] = "false",
                ["Recordings:Directory"] = Path.Combine(Path.GetTempPath(), $"li-rec-{Guid.NewGuid():N}"),
                // Production default is "off" (RecordingModeTests); the recording tests need it on.
                ["Recordings:Mode"] = "browser"
            };
            foreach (var kv in ExtraConfig)
                values[kv.Key] = kv.Value;
            config.AddInMemoryCollection(values);
        });
        builder.ConfigureServices(services =>
        {
            var remove = services.Where(d =>
                    d.ServiceType == typeof(AppDbContext)
                    || d.ServiceType == typeof(IUnitOfWork)
                    || d.ServiceType == typeof(DbContextOptions<AppDbContext>)
                    || d.ServiceType == typeof(IDbContextOptionsConfiguration<AppDbContext>)
                    || d.ServiceType == typeof(IEmailSender)
                    || d.ServiceType == typeof(ISmsSender))
                .ToList();
            foreach (var d in remove)
                services.Remove(d);

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite($"Data Source={_dbPath}"));
            services.AddScoped<IUnitOfWork, Infrastructure.Repository.UnitOfWork>();
            services.AddSingleton(EmailSender);
            services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<FakeEmailSender>());
            services.AddSingleton(SmsSender);
            services.AddSingleton<ISmsSender>(sp => sp.GetRequiredService<FakeSmsSender>());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try
        {
            if (File.Exists(_dbPath))
                File.Delete(_dbPath);
        }
        catch
        {
            // temp cleanup is best-effort
        }
    }
}
