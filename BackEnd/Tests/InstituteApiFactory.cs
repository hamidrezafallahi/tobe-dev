using Api;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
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

    private SqliteConnection? _finalConnection;
    protected virtual bool UseFinalProgramModel => false;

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
                    || d.ServiceType == typeof(FinalProgramDbContext)
                    || d.ServiceType == typeof(DbContextOptions<FinalProgramDbContext>)
                    || d.ServiceType == typeof(IDbContextOptionsConfiguration<FinalProgramDbContext>)
                    || d.ServiceType == typeof(IEmailSender)
                    || d.ServiceType == typeof(ISmsSender))
                .ToList();
            foreach (var d in remove)
                services.Remove(d);

            if (UseFinalProgramModel)
            {
                _finalConnection = new SqliteConnection($"Data Source={_dbPath}");
                _finalConnection.Open();
                // SQLite provider equivalents for the existing PostgreSQL scope checks.
                _finalConnection.CreateFunction<int?, int?, int>("num_nonnulls",
                    (a, b) => (a.HasValue ? 1 : 0) + (b.HasValue ? 1 : 0), isDeterministic: true);
                _finalConnection.CreateFunction<int?, int?, int?, int>("num_nonnulls",
                    (a, b, c) => (a.HasValue ? 1 : 0) + (b.HasValue ? 1 : 0) + (c.HasValue ? 1 : 0), isDeterministic: true);
                services.AddDbContext<AppDbContext, FinalProgramDbContext>(options => options.UseSqlite(_finalConnection));
            }
            else
            {
                // Pre-cutover regression fixtures only; neither repository is registered by the real API.
                services.AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={_dbPath}"));
                services.AddScoped<ICourseRepository, Infrastructure.Repository.CourseRepository>();
                services.AddScoped<ICoursePublicProfileRepository, Infrastructure.Repository.CoursePublicProfileRepository>();
            }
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
        if (disposing) _finalConnection?.Dispose();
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
