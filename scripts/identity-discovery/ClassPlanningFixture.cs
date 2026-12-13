using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Occurrences;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

internal static class ClassPlanningFixture
{
    private static void Require(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("PC-02C planning fixture: " + name);
    }

    private sealed class PausedScope(IClassPlanningWriteScope actual) : IClassPlanningWriteScope
    {
        public TaskCompletionSource Acquired { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<IClassPlanningTransaction> BeginAsync(CancellationToken ct)
        {
            var tx = await actual.BeginAsync(ct);
            Acquired.TrySetResult();
            try { await Release.Task.WaitAsync(TimeSpan.FromSeconds(8), ct); return tx; }
            catch { await tx.DisposeAsync(); throw; }
        }
    }

    public static async Task RunAsync(string connection, string expectedHead)
    {
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Require(settings.Host == "127.0.0.1" && settings.Database == "tobe_identity_restore_fixture"
            && settings.Username == "postgres", "fixed disposable target");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        var ct = deadline.Token;
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connection));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICourseClassRepository, CourseClassRepository>();
        services.AddScoped<IClassScheduleRepository, ClassScheduleRepository>();
        services.AddScoped<IClassSessionOccurrenceRepository, ClassSessionOccurrenceRepository>();
        services.AddScoped<IClassPlanningWriteScope, ClassPlanningWriteScope>();
        await using var root = services.BuildServiceProvider(validateScopes: true);
        int actorId, classId;
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        await using (var setup = root.CreateAsyncScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<AppDbContext>();
            Require((await db.Database.GetAppliedMigrationsAsync(ct)).Last() == expectedHead,
                "restored current migration head");
            actorId = await db.Users.Where(u => u.IsActive && !u.IsDeleted && u.Role.Name == RoleNames.Director)
                .Select(u => u.Id).FirstAsync(ct);
            var program = AcademicProgram.Create("Synthetic PC02C", "PC02CFIXTURE");
            var term = AcademicTerm.Create("Synthetic PC02C", "PC02CFIXTURE", start, start.AddDays(35));
            db.AcademicPrograms.Add(program);
            db.AcademicTerms.Add(term);
            await db.SaveChangesAsync(ct);
            var cls = CourseClass.Create("Synthetic PC02C", "A2", term.Id,
                programId: program.Id, plannedSessionCount: 3, sessionDurationMinutes: 90);
            db.CourseClasses.Add(cls);
            await db.SaveChangesAsync(ct);
            classId = cls.Id;
            db.ClassSchedules.Add(ClassSchedule.Create(classId, start.DayOfWeek, new TimeOnly(10, 0), new TimeOnly(11, 30)));
            await db.SaveChangesAsync(ct);
        }

        // Real handlers on independent PostgreSQL backends. Disjoint windows would exceed the
        // class cap without the advisory lock even though the timestamp unique index is satisfied.
        await using var a = root.CreateAsyncScope();
        await using var b = root.CreateAsyncScope();
        var dbA = a.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbB = b.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbA.Database.OpenConnectionAsync(ct);
        await dbB.Database.OpenConnectionAsync(ct);
        var pidA = ((NpgsqlConnection)dbA.Database.GetDbConnection()).ProcessID;
        var pidB = ((NpgsqlConnection)dbB.Database.GetDbConnection()).ProcessID;
        Require(pidA != pidB, "independent database backends");
        await using var observer = new NpgsqlConnection(connection);
        await observer.OpenAsync(ct);
        var paused = new PausedScope(a.ServiceProvider.GetRequiredService<IClassPlanningWriteScope>());
        var first = new GenerateClassOccurrencesCommandHandler(a.ServiceProvider.GetRequiredService<IUnitOfWork>(), paused)
            .Handle(new GenerateClassOccurrencesCommand(classId, 2, actorId, start), ct);
        Task<ServiceResult<GenerateOccurrencesResultDto>>? second = null;
        var blocked = false;
        try
        {
            var initial = await Task.WhenAny(first, paused.Acquired.Task).WaitAsync(TimeSpan.FromSeconds(5), ct);
            if (initial == first)
            {
                await first;
                throw new InvalidOperationException("PC-02C first handler completed before lock pause.");
            }
            second = new GenerateClassOccurrencesCommandHandler(b.ServiceProvider.GetRequiredService<IUnitOfWork>(),
                b.ServiceProvider.GetRequiredService<IClassPlanningWriteScope>())
                .Handle(new GenerateClassOccurrencesCommand(classId, 2, actorId, start.AddDays(14)), ct);
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (elapsed.Elapsed < TimeSpan.FromSeconds(3) && !second.IsCompleted)
            {
                await using var command = new NpgsqlCommand("SELECT @first = ANY(pg_blocking_pids(@second))", observer);
                command.Parameters.AddWithValue("first", pidA);
                command.Parameters.AddWithValue("second", pidB);
                if (await command.ExecuteScalarAsync(ct) is true) { blocked = true; break; }
                await Task.Delay(25, ct);
            }
        }
        finally
        {
            paused.Release.TrySetResult();
            if (second is null) await first;
            else await Task.WhenAll(first, second);
        }
        Require(blocked && second is not null, "actual PostgreSQL lock contention observed");
        var resultA = await first;
        var resultB = await second!;
        Require(resultA.IsSuccess && resultA.Data?.CreatedCount == 2, "first window created two");
        Require(resultB.IsSuccess && resultB.Data?.CreatedCount == 1 && resultB.Data?.RemainingSessionCount == 0,
            "second window re-read remaining capacity");

        await using var verify = root.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await verifyDb.ClassSessionOccurrences.Where(o => o.ClassId == classId).OrderBy(o => o.SequenceNo).ToListAsync(ct);
        Require(rows.Count == 3 && rows.Select(o => o.SequenceNo).SequenceEqual(new[] { 1, 2, 3 })
            && rows.Select(o => o.StartsAtUtc).Distinct().Count() == 3
            && rows.All(o => o.Status != OccurrenceStatus.Cancelled && o.EndsAtUtc - o.StartsAtUtc == TimeSpan.FromMinutes(90)),
            "persisted cap, unique sequence and timestamps");
        Console.WriteLine("PC02C_POSTGRES_CONCURRENT_GENERATION_COMPLETE: independent windows, real lock contention, 2+1 sessions");
    }
}
