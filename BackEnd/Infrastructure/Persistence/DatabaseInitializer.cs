using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");
        var configuration = sp.GetRequiredService<IConfiguration>();
        var passwordHasher = sp.GetRequiredService<IPasswordHasherService>();

        try
        {
            await db.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Migrate failed; falling back to EnsureCreated.");
            await db.Database.EnsureCreatedAsync();
        }

        await SeedAsync(db, configuration, passwordHasher, logger);
    }

    private static async Task SeedAsync(
        AppDbContext db,
        IConfiguration configuration,
        IPasswordHasherService passwordHasher,
        ILogger logger)
    {
        foreach (var roleName in RoleNames.All)
        {
            if (!await db.Roles.IgnoreQueryFilters().AnyAsync(r => r.Name == roleName))
            {
                db.Roles.Add(Role.Create(roleName));
            }
        }

        await db.SaveChangesAsync();

        var password = configuration["Seed:AdminPassword"]
            ?? configuration["Seed__AdminPassword"]
            ?? "ChangeMe!123";

        var seedUsers = new (string Email, string FullName, string Role)[]
        {
            ("director@institute.local", "Institute Director", RoleNames.Director),
            ("teacher@institute.local", "Default Teacher", RoleNames.Teacher),
            ("student@institute.local", "Default Student", RoleNames.Student),
            ("staff@institute.local", "Institute Staff", RoleNames.Staff),
            ("developer@institute.local", "System Developer", RoleNames.Developer)
        };

        foreach (var (email, fullName, roleName) in seedUsers)
        {
            if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == email))
                continue;

            var role = await db.Roles.FirstAsync(r => r.Name == roleName);
            var user = User.Create(email, "temp", fullName, role.Id);
            user.SetPasswordHash(passwordHasher.HashPassword(user, password));
            db.Users.Add(user);
            logger.LogInformation("Seeded user {Email} with role {Role}", email, roleName);
        }

        await db.SaveChangesAsync();
    }
}
