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

        // The application uses the final model. Reviewed data transfer and DDL are
        // an explicit operator migration, never an automatic startup operation.
        if (db is FinalProgramDbContext && db.Database.IsNpgsql())
        {
            await ProgramSchemaCompatibility.RequireFinalCompatibleAsync(db);
            if (db.Database.HasPendingModelChanges())
                throw new InvalidOperationException("Final Program model and snapshot differ.");
            if ((await db.Database.GetPendingMigrationsAsync()).Any())
                throw new InvalidOperationException("Final Program migration history has pending changes.");
        }
        else if (env.IsEnvironment("Testing") && !db.Database.IsNpgsql())
        {
            // Existing pre-cutover regression fixtures are isolated from the real host.
            await db.Database.EnsureCreatedAsync();
        }
        else
        {
            throw new InvalidOperationException("Normal API startup requires the final PostgreSQL Program model.");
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

        if (!await db.AcademicTerms.AnyAsync())
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var term = AcademicTerm.Create(
                "Legacy-Term",
                "LEGACY",
                today.AddMonths(-1),
                today.AddMonths(5));
            db.AcademicTerms.Add(term);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded AcademicTerm {Code}", term.Code);
        }

        var legacyTerm = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Code == "LEGACY")
            ?? await db.AcademicTerms.FirstAsync();

        // All new installations seed the canonical Program/Class catalog.
        // Historical Course data belongs to the reviewed migration, not startup.
        if (!await db.AcademicPrograms.AnyAsync())
        {
            var program = AcademicProgram.Create(
                "General English", "GE", "Core general English track");
            db.AcademicPrograms.Add(program);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded catalog Program {Code}", program.Code);
        }

        if (teacher is not null && !await db.CourseClasses.AnyAsync())
        {
            // Do not reactivate an inactive catalog or invent a mapping for existing installations.
            var demoProgram = await db.AcademicPrograms.Where(p => p.IsActive)
                .OrderBy(p => p.Id).FirstOrDefaultAsync();
            if (demoProgram is not null)
            {
                var courseClass = CourseClass.CreateForProgram(demoProgram,
                    "Conversation Club", "B1", legacyTerm.Id, 20, 90, teacher.Id, 10);
                db.CourseClasses.Add(courseClass);
                await db.SaveChangesAsync();
                logger.LogInformation("Seeded demo class {Title} on term {Term}", courseClass.Title, legacyTerm.Code);
            }
        }

        var unassigned = await db.CourseClasses.IgnoreQueryFilters()
            .Where(c => c.TermId == 0)
            .ToListAsync();
        foreach (var cls in unassigned)
        {
            if (!CefrLevels.TryNormalize(cls.Level, out var code))
            {
                logger.LogWarning("Class {Id} has non-CEFR level {Level}; term backfill skipped", cls.Id, cls.Level);
                continue;
            }
            cls.Update(cls.Title, code, legacyTerm.Id, cls.TeacherUserId, cls.Capacity, cls.IsActive);
        }
        if (unassigned.Count > 0)
            await db.SaveChangesAsync();

        var levelFixed = 0;
        foreach (var cls in await db.CourseClasses.ToListAsync())
        {
            if (!CefrLevels.TryNormalize(cls.Level, out var code))
            {
                logger.LogWarning("Class {Id} still has non-CEFR level {Level}", cls.Id, cls.Level);
                continue;
            }
            if (code == cls.Level)
                continue;
            cls.Update(cls.Title, code, cls.TermId, cls.TeacherUserId, cls.Capacity, cls.IsActive);
            levelFixed++;
        }
        if (levelFixed > 0)
        {
            await db.SaveChangesAsync();
            logger.LogInformation("Normalized {Count} Class levels to CEFR codes", levelFixed);
        }

        // Demo enrollments are initial-bootstrap data, not a recurring email-based lookup.
        if (teacher is not null && student is not null)
        {
            var demoClass = await db.CourseClasses
                .Include(c => c.Enrollments)
                .FirstOrDefaultAsync(c => c.TeacherUserId == teacher.Id)
                ?? await db.CourseClasses.Include(c => c.Enrollments).FirstOrDefaultAsync();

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
