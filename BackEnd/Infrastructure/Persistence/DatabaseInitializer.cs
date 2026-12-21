using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public const string DefaultSeedPassword = "ChangeMe!123";

    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");
        var configuration = sp.GetRequiredService<IConfiguration>();
        var passwordHasher = sp.GetRequiredService<IPasswordHasherService>();
        var env = sp.GetRequiredService<IHostEnvironment>();

        // Apply registered migrations before seeding, both for a fresh database
        // and for an existing database with pending migrations.
        if (db.Database.IsNpgsql())
        {
            if (db.Database.HasPendingModelChanges())
                throw new InvalidOperationException("AppDbContext model and snapshot differ.");
            await db.Database.MigrateAsync();
        }
        else if (env.IsEnvironment("Testing") && !db.Database.IsNpgsql())
        {
            // Existing pre-cutover regression fixtures are isolated from the real host.
            await db.Database.EnsureCreatedAsync();
        }
        else
        {
            throw new InvalidOperationException("Normal API startup requires the PostgreSQL model.");
        }

        await SeedAsync(db, configuration, passwordHasher, logger, env);
    }

    public static bool ShouldRefuseUserSeed(bool isProduction, string? password, bool allowDefaultInProduction)
    {
        if (!isProduction) return false;
        if (allowDefaultInProduction) return false;
        return string.IsNullOrWhiteSpace(password) || password == DefaultSeedPassword;
    }

    private static async Task SeedAsync(
        AppDbContext db,
        IConfiguration configuration,
        IPasswordHasherService passwordHasher,
        ILogger logger,
        IHostEnvironment env)
    {
        foreach (var roleName in RoleNames.All.Append(RoleNames.Guest))
        {
            if (!await db.Roles.IgnoreQueryFilters().AnyAsync(r => r.Name == roleName))
            {
                db.Roles.Add(Role.Create(roleName));
            }
        }

        await db.SaveChangesAsync();

        // Public-site content does not depend on the seed users, so it is seeded before any early return below.
        await SiteContentSeed.SeedAsync(db, env, logger);
        await LearningContentSeed.SeedAsync(db, logger);
        if (env.IsProduction())
            await ProductionPlacementSeed.SeedAsync(db, logger);

        var password = configuration["Seed:AdminPassword"]
            ?? configuration["Seed__AdminPassword"];
        var allowDefaultInProd = configuration.GetValue("Seed:AllowDefaultPasswordInProduction", false);

        if (ShouldRefuseUserSeed(env.IsProduction(), password, allowDefaultInProd))
        {
            logger.LogError(
                "Refusing to seed users in Production with missing or default Seed:AdminPassword. Set a strong Seed:AdminPassword.");
            return;
        }

        password ??= DefaultSeedPassword;

        var configuredPhone = configuration["Seed:Phone"];
        var normalizedPhone = LanguageInstitute.Application.Common.Identity.IdentityNormalizer.Phone(configuredPhone);
        if (env.IsProduction() && !await db.Users.IgnoreQueryFilters().AnyAsync() &&
            normalizedPhone.State != LanguageInstitute.Application.Common.Identity.IdentityValueState.Valid)
        {
            logger.LogError("Set a valid international Seed:Phone before bootstrapping production accounts.");
            return;
        }
        var seedPhone = normalizedPhone.Canonical ?? "+12025550123";

        var seedUsers = new (string Email, string FirstName, string LastName, string Role)[]
        {
            ("director@institute.local", "Institute", "Director", RoleNames.Director),
            ("teacher@institute.local", "Default", "Teacher", RoleNames.Teacher),
            ("student@institute.local", "Default", "Student", RoleNames.Student),
            ("staff@institute.local", "Institute", "Staff", RoleNames.Staff),
            ("developer@institute.local", "System", "Developer", RoleNames.Developer)
        };

        // Bootstrap users only when the directory is empty. Their emails are mutable login
        // handles, never persistent seed identities. Do not recreate an account after a rename.
        User? teacher = null;
        User? student = null;
        if (!await db.Users.IgnoreQueryFilters().AnyAsync())
        {
            foreach (var (email, firstName, lastName, roleName) in seedUsers)
            {
                var role = await db.Roles.FirstAsync(r => r.Name == roleName);
                var user = User.Create(email, "temp", firstName, lastName, role.Id, seedPhone,
                    username: roleName.ToLowerInvariant(), isForeignNational: true);
                user.SetPasswordHash(passwordHasher.HashPassword(user, password));
                user.SetMustChangePassword(false);
                db.Users.Add(user);
                if (roleName == RoleNames.Teacher) teacher = user;
                if (roleName == RoleNames.Student) student = user;
                logger.LogInformation("Bootstrapped user role {Role}", roleName);
            }
            await db.SaveChangesAsync();
        }

        // Production educational settings are entered by administrators.
        if (env.IsProduction()) return;

        if (!await db.AcademicTerms.AnyAsync())
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var term = AcademicTerm.Create(
                "Demo Term",
                "DEMO",
                today.AddMonths(-1),
                today.AddMonths(5));
            db.AcademicTerms.Add(term);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded AcademicTerm {Code}", term.Code);
        }

        var seedTerm = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Code == "DEMO")
            ?? await db.AcademicTerms.FirstAsync();

        // All new installations seed the canonical Course/Class catalog.
        // Historical Course data belongs to the reviewed migration, not startup.
        if (!await db.Courses.AnyAsync())
        {
            var program = Course.Create(
                "General English", "GE", "Core general English track");
            db.Courses.Add(program);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded catalog Course {Code}", program.Code);
        }

        if (teacher is not null && !await db.Classes.AnyAsync())
        {
            // Do not reactivate an inactive catalog or invent a mapping for existing installations.
            var demoCourse = await db.Courses.Where(p => p.IsActive)
                .OrderBy(p => p.Id).FirstOrDefaultAsync();
            if (demoCourse is not null)
            {
                var courseClass = Class.Create(demoCourse.Id,
                    "Conversation Club", "B1", seedTerm.Id, 20, 90, teacher.Id, 10);
                db.Classes.Add(courseClass);
                await db.SaveChangesAsync();
                logger.LogInformation("Seeded demo class {Title} on term {Term}", courseClass.Title, seedTerm.Code);
            }
        }

        // Demo enrollments are initial-bootstrap data, not a recurring email-based lookup.
        if (teacher is not null && student is not null)
        {
            var demoClass = await db.Classes
                .Include(c => c.Enrollments)
                .FirstOrDefaultAsync(c => c.TeacherUserId == teacher.Id)
                ?? await db.Classes.Include(c => c.Enrollments).FirstOrDefaultAsync();

            if (demoClass is not null
                && !await db.ClassEnrollments.AnyAsync(e => e.StudentUserId == student.Id))
            {
                db.ClassEnrollments.Add(ClassEnrollment.Create(demoClass.Id, student.Id));
                await db.SaveChangesAsync();
                logger.LogInformation("Seeded enrollment of default student into class {ClassId}", demoClass.Id);
            }
        }

        if (!await db.PlacementTests.AnyAsync())
        {
            var test = PlacementTest.Create("CEFR Placement v1", isPublished: true);
            var q1 = test.AddQuestion("Choose the correct form: She ___ to school every day.", 1);
            q1.AddChoice("go", false, 1);
            q1.AddChoice("goes", true, 2);
            q1.AddChoice("going", false, 3);
            var q2 = test.AddQuestion("Choose the best word: I have lived here ___ 2019.", 2);
            q2.AddChoice("since", true, 1);
            q2.AddChoice("for", false, 2);
            q2.AddChoice("at", false, 3);
            var q3 = test.AddQuestion("Choose the closest meaning of 'nevertheless'.", 3);
            q3.AddChoice("however", true, 1);
            q3.AddChoice("because", false, 2);
            q3.AddChoice("instead of", false, 3);
            var q4 = test.AddQuestion("Identify the tense: By next year she will have finished the course.", 4);
            q4.AddChoice("Future perfect", true, 1);
            q4.AddChoice("Present perfect", false, 2);
            q4.AddChoice("Past continuous", false, 3);
            db.PlacementTests.Add(test);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded PlacementTest {Title}", test.Title);
        }
    }
}
