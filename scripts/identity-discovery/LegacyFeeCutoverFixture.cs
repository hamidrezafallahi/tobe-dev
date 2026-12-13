using System.Data;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Tobe.LegacyFees;

internal static class LegacyFeeCutoverFixture
{
    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("PC03C fee fixture: " + detail);
    }
    private static void Reject(Action action, string message)
    {
        try { action(); }
        catch (InvalidOperationException ex) when (ex.Message.Contains(message, StringComparison.Ordinal)) { return; }
        throw new InvalidOperationException("PC03C expected rejection: " + message);
    }
    public static async Task RunAsync(string connection)
    {
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Require(settings.Host == "127.0.0.1" && settings.Database == "tobe_identity_restore_fixture"
            && settings.Username == "postgres", "fixed disposable target");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = deadline.Token;
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connection));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ICourseClassRepository, CourseClassRepository>();
        services.AddScoped<IFeePlanRepository, FeePlanRepository>();
        services.AddScoped<IGradebookWeightPolicyRepository, GradebookWeightPolicyRepository>();
        await using var root = services.BuildServiceProvider(validateScopes: true);

        string baselineHash, baselineCutoverHash;
        await using (var readScope = root.CreateAsyncScope())
        {
            var read = readScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var baseline = await FeeReportReader.ReadAsync(read, settings.Database, ct);
            baselineHash = FeeMigrationPlanner.Fingerprint(baseline);
            var baselineCutover = await LegacyCutover.ReportAsync(read, settings.Database, ct);
            baselineCutoverHash = LegacyCutover.Fingerprint(baselineCutover);
            Require(baselineCutover.ForeignKeys.Length == 5 &&
                !baselineCutover.Blockers.Any(x => x.Code == "UnexpectedCourseForeignKeys"),
                "actual restored PostgreSQL Course foreign keys match reviewed inventory");
            Require(LegacyCutover.Fingerprint(await LegacyCutover.ReportAsync(read, settings.Database, ct)) == baselineCutoverHash,
                "stable complete cutover report");
            Require(baseline.CanPrepare && baseline.Classes.Length == 0, "no preexisting legacy fixture classes");
            Require(FeeMigrationPlanner.Fingerprint(await FeeReportReader.ReadAsync(read, settings.Database, ct)) == baselineHash,
                "stable read-only report");
            try
            {
                await FeeReportReader.ReadAsync(read, "wrong_database_fixture", ct);
                throw new Exception("PC03C wrong target accepted.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "Database identity mismatch.") { }
        }

        await using (var scope = root.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var resolver = new ResolveClassFeePlanQueryHandler(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            var actor = await db.Users.Where(u => u.IsActive && !u.IsDeleted && u.Role.Name == "Director")
                .Select(u => u.Id).FirstAsync(ct);
            var student = await db.Users.Where(u => u.IsActive && !u.IsDeleted && u.Role.Name == "Student")
                .Select(u => u.Id).FirstAsync(ct);
            var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
            var term = AcademicTerm.Create("Synthetic PC03C", "PC03CFIXTURE", start, start.AddDays(40));
            var program = AcademicProgram.Create("Synthetic PC03C", "PC03CFIXTURE");
            db.AcademicTerms.Add(term); db.AcademicPrograms.Add(program);
            await db.SaveChangesAsync(ct);
            var courses = new[] {
                Course.Create(program.Id, "Legacy A1", "A1", defaultSessionCount: 24),
                Course.Create(program.Id, "Legacy A2", "A2", defaultSessionCount: 24),
                Course.Create(program.Id, "Legacy no tariff", "B1", defaultSessionCount: 24),
                Course.Create(program.Id, "Legacy unused", "B2", defaultSessionCount: 24)
            };
            db.Courses.AddRange(courses);
            await db.SaveChangesAsync(ct);
            var a = CourseClass.CreateFromCourse(courses[0], term.Id);
            var b = CourseClass.CreateFromCourse(courses[1], term.Id);
            var own = CourseClass.CreateFromCourse(courses[1], term.Id);
            var unpriced = CourseClass.CreateFromCourse(courses[2], term.Id);
            var direct = CourseClass.Create("New direct", "A2", term.Id, programId: program.Id,
                plannedSessionCount: 24, sessionDurationMinutes: 90);
            db.CourseClasses.AddRange(a, b, own, unpriced, direct);
            await db.SaveChangesAsync(ct);
            var aFee = FeePlan.ForCourse(courses[0].Id, "A1 tuition", 1000000.25m);
            var bDefault = FeePlan.ForCourse(courses[1].Id, "A2 default", 1500000m);
            var bTerm = FeePlan.ForCourse(courses[1].Id, "A2 term", 1700000m, term.Id);
            var ownFee = FeePlan.ForClass(own.Id, "Explicit free class", 0m, term.Id);
            var programFee = FeePlan.ForProgram(program.Id, "New program", 2500000m);
            var orphan = FeePlan.ForCourse(courses[3].Id, "Unused price", 3000000m);
            var oldDeleted = FeePlan.ForCourse(courses[0].Id, "Deleted old tariff", 500000m);
            db.FeePlans.AddRange(aFee, bDefault, bTerm, ownFee, programFee, orphan, oldDeleted);
            db.GradebookWeightPolicies.AddRange(
                GradebookWeightPolicy.ForCourse(courses[0].Id, 30, 30, 40),
                GradebookWeightPolicy.ForCourse(courses[1].Id, 25, 50, 25),
                GradebookWeightPolicy.ForClass(own.Id, 10, 20, 70));
            await db.SaveChangesAsync(ct);
            // Deleted rows remain in the archive and are excluded from runtime resolution.
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE public.\"FeePlans\" SET \"IsDeleted\"=true WHERE \"Id\"={oldDeleted.Id}", ct);
            var enrollment = ClassEnrollment.Create(a.Id, student, actor);
            db.ClassEnrollments.Add(enrollment);
            await db.SaveChangesAsync(ct);
            var invoice = Invoice.IssueFromEnrollment(enrollment.Id, student, "IRR", start, start.AddDays(14),
                new[] { new InvoiceLineDraft(aFee.Title, aFee.Amount, 1, aFee.Id) }, actor);
            invoice.RecordManualPayment(250000m, PaymentMethod.Cash, actor, "synthetic-pc03c");
            db.Invoices.Add(invoice);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();

            var blocked = FeeMigrationPlanner.Analyze(await FeeSnapshotReader.ReadAsync(db, ct));
            Require(!blocked.CanPrepare && blocked.Blockers.Any(i => i.Code == "UnpricedClassWouldInherit" && i.Ids.Contains(unpriced.Id)),
                "unpriced class cannot inherit silently");
            Require(blocked.Conflicts.Any(g => g.ProgramId == program.Id && g.TermId == null && g.FeePlanIds.Contains(aFee.Id)
                && g.FeePlanIds.Contains(bDefault.Id)), "different course fees reported");
            Require(blocked.CoursesWithoutClasses.Contains(courses[3].Id), "unused course reported");
            Require(blocked.LegacyTariffs.Single(t => t.FeePlanId == aFee.Id).InvoiceLineCount == 1, "historical reference inventoried");
            Require(blocked.LegacyTariffs.Single(t => t.FeePlanId == oldDeleted.Id).Deleted, "soft-deleted archive row retained");
            Reject(() => FeeMigrationPlanner.PrepareOverrides(blocked.Snapshot, FeeMigrationPlanner.Fingerprint(blocked)), "unresolved blockers");

            // A duplicate is valid in the old schema but cannot be chosen arbitrarily.
            await tx.CreateSavepointAsync("duplicate_fixture", ct);
            var duplicate = FeePlan.ForCourse(courses[0].Id, "Duplicate", 999m);
            db.FeePlans.Add(duplicate);
            await db.SaveChangesAsync(ct);
            var duplicated = FeeMigrationPlanner.Analyze(await FeeSnapshotReader.ReadAsync(db, ct));
            Require(duplicated.Blockers.Any(i => i.Code == "DuplicateCourseTariff" && i.Ids.Contains(duplicate.Id))
                && duplicated.Classes.Single(x => x.ClassId == a.Id).Action == "ReviewDuplicate", "duplicate scope detected");
            await tx.RollbackToSavepointAsync("duplicate_fixture", ct);
            db.ChangeTracker.Clear();

            // Explicit synthetic policy: unpriced class receives a reviewed class-specific tariff.
            // No implicit zero or program-price adoption is performed by the planner.
            var reviewedFee = FeePlan.ForClass(unpriced.Id, "Reviewed class tuition", 900000m, term.Id);
            db.FeePlans.Add(reviewedFee);
            await db.SaveChangesAsync(ct);
            var report = FeeMigrationPlanner.Analyze(await FeeSnapshotReader.ReadAsync(db, ct));
            Require(report.CanPrepare, "reviewed fixture has no automatic-preparation blockers");
            var fingerprint = FeeMigrationPlanner.Fingerprint(report);
            Require(FeeMigrationPlanner.Fingerprint(FeeMigrationPlanner.Analyze(report.Snapshot with
            { Tariffs = report.Snapshot.Tariffs.Reverse().ToArray() })) == fingerprint, "canonical ordering");
            var changed = report.Snapshot with { Tariffs = report.Snapshot.Tariffs.Select(x => x.Id == aFee.Id
                ? x with { Amount = x.Amount + 1m } : x).ToArray() };
            Reject(() => FeeMigrationPlanner.PrepareOverrides(changed, fingerprint), "review is stale");
            var cutover = await LegacyCutover.ReadAsync(db, ct);
            Require(cutover.CanPrepare, "complete cutover fixture has no unresolved blockers: " +
                string.Join(",", cutover.Blockers.Select(x => x.Code)));
            var cutoverFingerprint = LegacyCutover.Fingerprint(cutover);
            await tx.CreateSavepointAsync("schema_drift", ct);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE public."Pc05bUnexpectedFixture" (
                    "CourseId" integer REFERENCES public."Courses"("Id"))
                """, ct);
            var drifted = await LegacyCutover.ReadAsync(db, ct);
            Require(drifted.Blockers.Any(x => x.Code == "UnexpectedCourseForeignKeys"),
                "unreviewed actual foreign key blocks preparation");
            await tx.RollbackToSavepointAsync("schema_drift", ct);
            await tx.CreateSavepointAsync("profile_review", ct);
            db.CoursePublicProfiles.Add(CoursePublicProfile.Create(courses[0].Id, "English",
                "Synthetic profile", null, null, null, null, TeachingModes.Online, false));
            var lesson = GrammarLesson.Create("Synthetic PC05B", "synthetic-pc05b", "Fixture only", "A1");
            lesson.SetRelatedCourse(courses[0].Id);
            db.GrammarLessons.Add(lesson);
            db.NotificationBroadcasts.Add(NotificationBroadcast.Publish(BroadcastAudience.Course,
                courses[0].Id, "Legacy A1", actor, "Fixture", "Synthetic history", 0));
            await db.SaveChangesAsync(ct);
            var profileBlocked = await LegacyCutover.ReadAsync(db, ct);
            Require(profileBlocked.Blockers.Any(x => x.Code == "PublicProfileArchiveAndMappingReview"),
                "profile cannot be silently merged or published");
            Require(profileBlocked.Blockers.Any(x => x.Code == "GrammarProgramMappingReview")
                && profileBlocked.Blockers.Any(x => x.Code == "HistoricalCourseAudienceArchiveReview"),
                "grammar links and original audience IDs require explicit review");
            Reject(() => LegacyCutover.Prepare(profileBlocked, cutoverFingerprint), "review is stale");
            Reject(() => LegacyCutover.Prepare(profileBlocked, LegacyCutover.Fingerprint(profileBlocked)), "unresolved blockers");
            await tx.RollbackToSavepointAsync("profile_review", ct);
            db.ChangeTracker.Clear();
            var fresh = await LegacyCutover.ReadAsync(db, ct);
            var (overrides, weightCopies) = LegacyCutover.Prepare(fresh, cutoverFingerprint, actor);
            Require(weightCopies.Length == 2 && weightCopies.Any(x => x.ClassId == a.Id && x.AttendancePercent == 30)
                && weightCopies.Any(x => x.ClassId == b.Id && x.HomeworkPercent == 50)
                && cutover.Weights.Single(x => x.ClassId == own.Id).Action == "KeepClass"
                && cutover.Weights.Single(x => x.ClassId == unpriced.Id).Action == "KeepDefault",
                "copy exact inherited weights; keep existing class and defaults");
            Require(overrides.Length == 2 && overrides.Any(x => x.ClassId == a.Id && x.Amount == aFee.Amount)
                && overrides.Any(x => x.ClassId == b.Id && x.Amount == bTerm.Amount), "copy exact term/default fees only");
            Require(report.Classes.Single(x => x.ClassId == own.Id).Action == "KeepClassOverride", "existing zero override preserved");

            async Task<string> FinancialDigest() => await db.Database.SqlQueryRaw<string>("""
                SELECT md5(
                    coalesce((SELECT jsonb_agg(to_jsonb(i) ORDER BY i."Id")::text FROM public."Invoices" i),'[]') ||
                    coalesce((SELECT jsonb_agg(to_jsonb(l) ORDER BY l."Id")::text FROM public."InvoiceLineItems" l),'[]') ||
                    coalesce((SELECT jsonb_agg(to_jsonb(p) ORDER BY p."Id")::text FROM public."PaymentRecords" p),'[]')
                ) AS "Value"
                """).SingleAsync(ct);
            var before = await FinancialDigest();
            var legacyBefore = report.LegacyTariffs;
            var ids = new[] { a.Id, b.Id, own.Id, unpriced.Id, direct.Id };
            var beforeResolve = new Dictionary<int, LanguageInstitute.Application.Dtos.ResolvedFeePlanDto>();
            var beforeWeights = new Dictionary<int, ResolvedWeights>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            foreach (var id in ids)
            {
                var response = await resolver.Handle(new ResolveClassFeePlanQuery(id), ct);
                Require(response.IsSuccess && response.Data is not null, "runtime resolver before rehearsal");
                beforeResolve[id] = response.Data!;
                beforeWeights[id] = await GradebookWeightResolver.ResolveAsync(uow,
                    await db.CourseClasses.AsNoTracking().SingleAsync(x => x.Id == id, ct), ct);
            }
            db.FeePlans.AddRange(overrides);
            db.GradebookWeightPolicies.AddRange(weightCopies);
            await db.SaveChangesAsync(ct);
            // Simulate only the financial effect of future Course removal, in this isolated rollback transaction.
            // Course rows, original tariffs and all other dependencies remain intact.
            await db.CourseClasses.Where(c => ids.Contains(c.Id) && c.CourseId != null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.CourseId, (int?)null), ct);
            db.ChangeTracker.Clear();
            foreach (var id in ids)
            {
                var result = await resolver.Handle(new ResolveClassFeePlanQuery(id), ct);
                var previous = beforeResolve[id];
                var previousWeight = beforeWeights[id];
                var currentWeight = await GradebookWeightResolver.ResolveAsync(uow,
                    await db.CourseClasses.AsNoTracking().SingleAsync(x => x.Id == id, ct), ct);
                Require(currentWeight.AttendancePercent == previousWeight.AttendancePercent
                    && currentWeight.HomeworkPercent == previousWeight.HomeworkPercent
                    && currentWeight.QuizzesPercent == previousWeight.QuizzesPercent,
                    "exact runtime grade weight parity for " + id);
                Require(result.IsSuccess && result.Data is { Exists: true } now && previous.Exists
                    && now.Amount == previous.Amount && now.Title == previous.Title && now.Currency == previous.Currency,
                    "exact runtime fee parity for " + id);
                if (id == own.Id || id == unpriced.Id || id == direct.Id)
                    Require(result.Data!.FeePlanId == previous.FeePlanId, "existing fee identity retained");
            }
            var afterSnapshot = await FeeSnapshotReader.ReadAsync(db, ct);
            Require(report.Snapshot.Tariffs.All(t => afterSnapshot.Tariffs.Contains(t)), "all original tariff rows unchanged");
            var afterCutover = await LegacyCutover.ReadAsync(db, ct);
            Require(cutover.WeightRows.All(w => afterCutover.WeightRows.Contains(w)), "original weight rows retained");
            Require(await FinancialDigest() == before, "all invoice, line and payment rows unchanged");
            Require(afterSnapshot.InvoiceReferences.Single(x => x.FeePlanId == aFee.Id).InvoiceLineCount == 1,
                "original historical fee reference unchanged");
            Require(FeeMigrationPlanner.Analyze(afterSnapshot).Classes.Length == 0, "detachment rehearsal left no legacy class");
            await tx.RollbackAsync(ct);
        }

        await using (var verify = root.CreateAsyncScope())
        {
            var db = verify.ServiceProvider.GetRequiredService<AppDbContext>();
            var after = await FeeReportReader.ReadAsync(db, settings.Database, ct);
            Require(FeeMigrationPlanner.Fingerprint(after) == baselineHash, "all fixture writes rolled back");
            Require(LegacyCutover.Fingerprint(await LegacyCutover.ReportAsync(db, settings.Database, ct)) == baselineCutoverHash,
                "complete cutover manifest restored after rollback");
        }
        Console.WriteLine("PC03C_LEGACY_FEE_REHEARSAL_COMPLETE: exact runtime fee parity, conflicts, historical invoice/payment and rollback");
        Console.WriteLine("PC05B_CUTOVER_PREPARATION_COMPLETE: schema inventory, reviewed copies, runtime fee/grade parity and rollback");
    }
}
