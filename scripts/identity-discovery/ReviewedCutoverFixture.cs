using System.Data;
using LanguageInstitute.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Tobe.LegacyFees;

internal static class ReviewedCutoverFixture
{
    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("PC05B reviewed transfer: " + detail);
    }

    public static async Task CheckSchemaAsync(AppDbContext db, NpgsqlConnection sql, string prior, string migration)
    {
        var history = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Require(history.Last() == prior, "schema rehearsal baseline");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migration);
        async Task<object?> Scalar(string statement)
        {
            await using var cmd = new NpgsqlCommand(statement, sql);
            return await cmd.ExecuteScalarAsync();
        }
        async Task Execute(string statement)
        {
            await using var cmd = new NpgsqlCommand(statement, sql);
            await cmd.ExecuteNonQueryAsync();
        }
        Require(await Scalar("""
            SELECT to_regclass('public."LegacyCourseCutoverArchive"') IS NOT NULL
              AND EXISTS (SELECT 1 FROM pg_constraint WHERE conname='FK_GrammarLessons_Programs_RelatedProgramId'
                  AND conrelid='public."GrammarLessons"'::regclass AND confdeltype='r')
              AND NOT EXISTS (SELECT 1 FROM public."GrammarLessons" WHERE "RelatedProgramId" IS NOT NULL)
            """) is true, "additive schema, no automatic link");
        await Execute("""
            INSERT INTO public."LegacyCourseCutoverArchive" ("SourceKind","SourceId","ReviewFingerprint","Payload")
            VALUES ('SyntheticGuard',1,repeat('a',64),'{}'::jsonb)
            """);
        try
        {
            await migrator.MigrateAsync(prior);
            throw new InvalidOperationException("PC05B unsafe archive downgrade succeeded.");
        }
        catch (PostgresException ex) when (ex.SqlState == "P0001" &&
            ex.MessageText.Contains("Reviewed legacy migration data exists", StringComparison.Ordinal)) { }
        Require(await Scalar("""SELECT count(*)=1 FROM public."LegacyCourseCutoverArchive" """) is true &&
            (await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(history.Append(migration)),
            "downgrade guard retained archive and history");
        await Execute("""DELETE FROM public."LegacyCourseCutoverArchive" WHERE "SourceKind"='SyntheticGuard' AND "SourceId"=1 """);
        await migrator.MigrateAsync(prior);
        Require(await Scalar("""SELECT to_regclass('public."LegacyCourseCutoverArchive"') IS NULL """) is true &&
            (await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(history), "empty downgrade restores schema");
        Console.WriteLine("PC05B_ARCHIVE_SCHEMA_UP_DOWN_COMPLETE");
    }

    public static async Task RunAsync(string connectionString)
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        Require(settings.Host == "127.0.0.1" && settings.Database == "tobe_identity_restore_fixture" &&
            settings.Username == "postgres", "fixed disposable database");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var ct = timeout.Token;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);
        // Guard must use host and port separately and reject other target configurations
        // before any database connection or write. All negative cases use loopback addresses.
        async Task RejectTargetAsync(string configuredConnection, string expectedDatabase)
        {
            await using var rejectedDb = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(configuredConnection).Options);
            try
            {
                await ReviewedCutover.RehearseAsync(rejectedDb, expectedDatabase,
                    new CutoverReview(new string('0',64), [], [], []), ct);
            }
            catch (InvalidOperationException ex) when (ex.Message == "Rehearsal requires the fixed disposable restore database.")
            {
                Require(rejectedDb.Database.GetDbConnection().State == ConnectionState.Closed,
                    "invalid target rejected without opening connection");
                return;
            }
            throw new InvalidOperationException("PC05B invalid rehearsal target accepted.");
        }
        await RejectTargetAsync(connectionString, "wrong_database_fixture");
        await RejectTargetAsync(new NpgsqlConnectionStringBuilder(connectionString)
            { Database = "wrong_database_fixture" }.ConnectionString, settings.Database);
        await RejectTargetAsync(new NpgsqlConnectionStringBuilder(connectionString)
            { Host = "127.0.0.2" }.ConnectionString, settings.Database);
        var baselineReport = await LegacyCutover.ReportAsync(db, settings.Database, ct);
        var baseline = LegacyCutover.Fingerprint(baselineReport);
        Require(baselineReport.CanPrepare, "clean disposable baseline");
        var baselineReadiness = await CutoverReadiness.ReportAsync(db, settings.Database, ct);
        Require(baselineReadiness.SourceFingerprint == baseline && !baselineReadiness.PhysicalRemovalAuthorized,
            "read-only readiness is bound to source and cannot authorize removal");
        await ReviewedCutover.RehearseAsync(db, settings.Database, new CutoverReview(baseline, [], [], []), ct);
        var baselineSchema = await ReviewedCutover.RehearseFinalSchemaAsync(db, settings.Database, new CutoverReview(baseline, [], [], []), ct);
        Require(!baselineSchema.PhysicalRemovalAuthorized && baselineSchema.Schema.SourceAndFinancialParity &&
            !baselineSchema.Schema.RuntimeModelCompatible && baselineSchema.Schema.FinalModelCompatible,
            "empty final-schema rehearsal is not release authorization");
        Require(LegacyCutover.Fingerprint(await LegacyCutover.ReportAsync(db, settings.Database, ct)) == baseline,
            "rollback-only entry point retains baseline");
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            async Task<int> ArchiveCount() => await db.Database.SqlQueryRaw<int>("""
                SELECT count(*)::integer AS "Value" FROM public."LegacyCourseCutoverArchive"
                """).SingleAsync(ct);
            async Task Reject(CutoverReview review, string expected)
            {
                try { await ReviewedCutover.StageAsync(db, review, ct); }
                catch (InvalidOperationException ex) when (ex.Message.Contains(expected, StringComparison.Ordinal))
                {
                    Require(await ArchiveCount() == 0, "rejected review wrote no archive");
                    return;
                }
                throw new InvalidOperationException("PC05B expected rejection: " + expected);
            }
            var actor = await db.Users.Where(u => u.IsActive && !u.IsDeleted && u.Role.Name == "Director")
                .Select(u => u.Id).FirstAsync(ct);
            var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
            var program = AcademicProgram.Create("Synthetic PC05B review", "PC05BREVIEW");
            var term = AcademicTerm.Create("Synthetic PC05B review", "PC05BREVIEW", start, start.AddDays(40));
            db.AcademicPrograms.Add(program);
            db.AcademicTerms.Add(term);
            await db.SaveChangesAsync(ct);
            var course = Course.Create(program.Id, "Legacy A1 review", "A1", defaultSessionCount: 24);
            var other = Course.Create(program.Id, "Legacy A2 review", "A2", defaultSessionCount: 24);
            db.Courses.AddRange(course, other);
            await db.SaveChangesAsync(ct);
            var teacher = await db.Users.Where(u => u.IsActive && !u.IsDeleted && u.Role.Name == "Teacher")
                .Select(u => u.Id).FirstAsync(ct);
            var cls = CourseClass.CreateFromCourse(course, term.Id, teacherUserId: teacher);
            db.CourseClasses.Add(cls);
            await db.SaveChangesAsync(ct);
            var student = await db.Users.Where(u => u.IsActive && !u.IsDeleted && u.Role.Name == "Student")
                .Select(u => u.Id).FirstAsync(ct);
            var enrollment = ClassEnrollment.Create(cls.Id, student, actor);
            var schedule = ClassSchedule.Create(cls.Id, start.DayOfWeek, new TimeOnly(10,0), new TimeOnly(11,30));
            db.ClassEnrollments.Add(enrollment);
            db.ClassSchedules.Add(schedule);
            await db.SaveChangesAsync(ct);
            var starts = start.ToDateTime(new TimeOnly(10,0), DateTimeKind.Utc);
            var occurrence = ClassSessionOccurrence.Create(cls.Id, starts, starts.AddMinutes(90), 1, schedule.Id);
            db.ClassSessionOccurrences.Add(occurrence);
            await db.SaveChangesAsync(ct);
            var attendance = AttendanceRecord.MarkManual(occurrence.Id, student, AttendanceStatus.Present, actor);
            db.AttendanceRecords.Add(attendance);
            var fee = FeePlan.ForCourse(course.Id, "Reviewed fee", 1250000m);
            var weight = GradebookWeightPolicy.ForCourse(course.Id, 35, 40, 25);
            var profile = CoursePublicProfile.Create(course.Id, "English", "Exact source summary",
                "Exact source detail", "Exact highlight", "Exact audience", null, TeachingModes.Online, true);
            var otherProfile = CoursePublicProfile.Create(other.Id, "English", "Separate source",
                null, null, null, null, TeachingModes.Online, false);
            var lesson = GrammarLesson.Create("Synthetic reviewed grammar", "synthetic-reviewed-grammar", "Fixture only", "A1");
            lesson.SetRelatedCourse(course.Id);
            var audience = NotificationBroadcast.Publish(BroadcastAudience.Course, course.Id, "Legacy A1 review",
                actor, "Fixture", "Synthetic history", 0);
            db.FeePlans.Add(fee);
            db.GradebookWeightPolicies.Add(weight);
            db.CoursePublicProfiles.AddRange(profile, otherProfile);
            db.GrammarLessons.Add(lesson);
            db.NotificationBroadcasts.Add(audience);
            await db.SaveChangesAsync(ct);
            var invoice = Invoice.IssueFromEnrollment(enrollment.Id, student, "IRR", start, start.AddDays(14),
                new[] { new InvoiceLineDraft(fee.Title, fee.Amount, 1, fee.Id) }, actor);
            invoice.RecordManualPayment(250000m, PaymentMethod.Cash, actor, "synthetic-pc05c");
            db.Invoices.Add(invoice);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            var fresh = await LegacyCutover.ReadAsync(db, ct);
            var review = new CutoverReview(LegacyCutover.Fingerprint(fresh),
                [new(profile.Id, program.Id, true), new(otherProfile.Id, program.Id, false)],
                [new(lesson.Id, program.Id)], [audience.Id]);
            await Reject(review with { SourceFingerprint = new string('0',64) }, "review is stale");
            await Reject(review with { ArchivedAudienceIds = [] }, "cover each source exactly once");
            await Reject(review with { Profiles = [new(profile.Id, program.Id, true), new(otherProfile.Id, program.Id, true)] },
                "overwrite existing, ambiguous or unavailable content");
            await Reject(review with { Grammar = [new(lesson.Id, program.Id + 1000000)] }, "compatible reviewed language and level");
            // The same reviewed fingerprint must reject even a change outside the old fee manifest.
            await tx.CreateSavepointAsync("pc05c_stale_education", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public."AttendanceRecords" SET "Note"='Synthetic changed note' WHERE "Id"={attendance.Id}
                """, ct);
            await Reject(review, "review is stale");
            await tx.RollbackToSavepointAsync("pc05c_stale_education", ct);
            db.ChangeTracker.Clear();

            await tx.CreateSavepointAsync("pc05c_invalid_relationship", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public."Invoices" SET "StudentUserId"={actor} WHERE "Id"={invoice.Id}
                """, ct);
            var invalid = review with { SourceFingerprint = LegacyCutover.Fingerprint(await LegacyCutover.ReadAsync(db, ct)) };
            try
            {
                await CutoverReconciliation.RunAsync(db, invalid, ct);
                throw new InvalidOperationException("PC05C invalid relationship accepted.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("invoice-enrollment-student-mismatch", StringComparison.Ordinal)) { }
            Require(await ArchiveCount() == 0, "invalid relationship rejected before staging");
            await tx.RollbackToSavepointAsync("pc05c_invalid_relationship", ct);
            db.ChangeTracker.Clear();

            await tx.CreateSavepointAsync("pc05c_reconciliation", ct);
            var reconciled = await CutoverReconciliation.RunAsync(db, review, ct);
            Require(reconciled.Integrity.DetachedClasses == 1 && reconciled.Integrity.VerifiedCopies == 2 &&
                reconciled.Integrity.RuntimeFeeParity && reconciled.Integrity.RuntimeGradeWeightParity &&
                reconciled.Integrity.PublicDraftAndGrammarParity && reconciled.Integrity.RelationshipsAndDuplicatesValid,
                "full simulated detachment reconciliation");
            Require(!reconciled.Readiness.PublicParity &&
                reconciled.Readiness.LostPlacementClasses.Contains(cls.Id) &&
                reconciled.Readiness.Routes.Any(x => x.CourseId == course.Id && !x.CompatibleCandidate &&
                    x.Reason == "PublishedProgramMissing"), "draft-only target blocks loss of public offering");
            Require(reconciled.Integrity.FinancialTotals.Any(t => t.Kind == "InvoiceGross" && t.Currency == "IRR" &&
                    !t.Deleted && t.Amount >= fee.Amount) &&
                reconciled.Integrity.FinancialTotals.Any(t => t.Kind == "Payment" && t.Currency == "IRR" &&
                    !t.Deleted && t.Amount >= 250000m), "currency-specific gross and payment totals");
            Require(new[] { "ClassEnrollments", "ClassSchedules", "ClassSessionOccurrences", "AttendanceRecords",
                "Invoices", "InvoiceLineItems", "PaymentRecords" }.All(name =>
                    reconciled.Integrity.ProtectedTables.Any(t => t.Table == name && t.Rows > 0)),
                "nonempty academic and financial evidence");
            await tx.RollbackToSavepointAsync("pc05c_reconciliation", ct);
            db.ChangeTracker.Clear();
            Require(LegacyCutover.Fingerprint(await LegacyCutover.ReadAsync(db, ct)) == review.SourceFingerprint &&
                await ArchiveCount() == 0, "simulated detachment rolled back exactly");
            Console.WriteLine("PC05C_DATA_RECONCILIATION_COMPLETE: protected rows, source archive, runtime fees and grades, draft and grammar, rollback");

            // A separately published compatible target preserves the existing placement, while the
            // old URL still requires human approval. Test actual REST + MCP application handlers.
            await tx.CreateSavepointAsync("pc05d_published_target", ct);
            var publishedProgram = await db.AcademicPrograms.SingleAsync(x => x.Id == program.Id, ct);
            publishedProgram.UpdatePublicProfile("English", "Reviewed summary", "Reviewed detail", null,
                null, null, true, 0, actor);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            var publishedReview = review with
            {
                SourceFingerprint = LegacyCutover.Fingerprint(await LegacyCutover.ReadAsync(db, ct)),
                Profiles = [new(profile.Id, program.Id, false), new(otherProfile.Id, program.Id, false)]
            };
            var publishedResult = await CutoverReconciliation.RunAsync(db, publishedReview, ct);
            Require(!publishedResult.Readiness.LostPlacementClasses.Contains(cls.Id) &&
                !publishedResult.Readiness.NewlyVisibleClasses.Contains(cls.Id) &&
                !publishedResult.Readiness.ChangedPlacementClasses.Contains(cls.Id) &&
                publishedResult.Readiness.RestMcpMismatchClasses.Length == 0 &&
                publishedResult.Readiness.RestMcpMismatchPrograms.Length == 0 &&
                publishedResult.Readiness.Routes.Any(x => x.CourseId == course.Id && x.CompatibleCandidate &&
                    x.Reason == "ExplicitRouteReviewRequired") &&
                !publishedResult.Readiness.PublicParity, "published target preserves placement and MCP; route approval still required");
            var routeReview = new RouteReview(publishedReview.SourceFingerprint,
                publishedResult.Staging.ReviewFingerprint, [new(course.Id, program.Id)]);
            var routeManifest = ReviewedRouteManifest.Build(publishedReview, publishedResult, routeReview);
            Require(routeManifest.Version == 1 && routeManifest.Routes.Length == 1 &&
                routeManifest.Routes[0] == new ApprovedLegacyRoute(course.Id, program.Id, "English", "A1"),
                "exact reviewed portable legacy URL mapping");
            void RejectRoute(RouteReview candidate, string reason)
            {
                try
                {
                    ReviewedRouteManifest.Build(publishedReview, publishedResult, candidate);
                    throw new InvalidOperationException("PC06D invalid route review accepted.");
                }
                catch (InvalidOperationException ex) when (ex.Message.StartsWith("PC06D route review failed:", StringComparison.Ordinal) &&
                    ex.Message.Contains(reason, StringComparison.Ordinal)) { }
            }
            RejectRoute(routeReview with { Routes = [] }, "approve each");
            RejectRoute(routeReview with { Routes = [new(course.Id, program.Id), new(course.Id, program.Id)] }, "approve each");
            RejectRoute(routeReview with { Routes = [new(course.Id, program.Id + 1)] }, "compatible pair");
            RejectRoute(routeReview with { SourceFingerprint = new string('0',64) }, "stale");
            try
            {
                ReviewedRouteManifest.Build(review, reconciled, new RouteReview(review.SourceFingerprint,
                    reconciled.Staging.ReviewFingerprint, [new(course.Id, program.Id)]));
                throw new InvalidOperationException("PC06D draft route accepted.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("unresolved public visibility", StringComparison.Ordinal)) { }
            Console.WriteLine("PC06D_REVIEWED_ROUTE_MANIFEST_COMPLETE: exact coverage, compatible pairs, stale and draft rejection");
            await tx.RollbackToSavepointAsync("pc05d_published_target", ct);
            db.ChangeTracker.Clear();
            Require(LegacyCutover.Fingerprint(await LegacyCutover.ReadAsync(db, ct)) == review.SourceFingerprint &&
                await ArchiveCount() == 0, "public rehearsal rolled back exactly");
            Console.WriteLine("PC05D_PUBLIC_READINESS_COMPLETE: loss detected, compatible target parity, route approval gate, rollback");

            // A previously unknown dependent view must block physical removal, never cascade.
            await tx.CreateSavepointAsync("pc06c_unknown_dependency", ct);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE VIEW public."SyntheticPc06cDependency" AS SELECT "CourseId" FROM public."CourseClasses"
                """, ct);
            try
            {
                await FinalSchemaRehearsal.RunAsync(db, review, ct);
                throw new InvalidOperationException("PC06C unexpected dependency was removed.");
            }
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "2BP01") { }
            await tx.RollbackToSavepointAsync("pc06c_unknown_dependency", ct);
            db.ChangeTracker.Clear();
            Require(LegacyCutover.Fingerprint(await LegacyCutover.ReadAsync(db, ct)) == review.SourceFingerprint &&
                await ArchiveCount() == 0, "unexpected dependency failure rolled back exactly");

            await tx.CreateSavepointAsync("pc06c_final_schema", ct);
            var finalSchema = await FinalSchemaRehearsal.RunAsync(db, review, ct);
            Require(!finalSchema.PhysicalRemovalAuthorized && finalSchema.Schema.ArchivedFeeRows == 1 &&
                finalSchema.Schema.ArchivedWeightRows == 1 && finalSchema.Schema.HistoricalInvoiceReferences == 1 &&
                finalSchema.Schema.RemovedCourseRows == 2 && finalSchema.Schema.RemovedProfileRows == 2 &&
                finalSchema.Schema.ForeignKeysPreserved && finalSchema.Schema.HistoricalRowsImmutable &&
                finalSchema.Schema.SourceAndFinancialParity && finalSchema.Schema.FinalModelCompatible &&
                !finalSchema.Reconciliation.Readiness.PublicParity,
                "physical schema evidence preserves financial references and retains public blockers");
            Require(await db.Database.SqlQueryRaw<int>("""
                SELECT count(*)::int AS "Value" FROM public."InvoiceLineItems" l JOIN public."FeePlans" f ON f."Id"=l."FeePlanId"
                WHERE f."ArchivedCourseId" IS NOT NULL AND f."Amount"=1250000
                """).SingleAsync(ct) == 1, "historical invoice still resolves its original tariff");
            Require(!finalSchema.Schema.RuntimeModelCompatible &&
                finalSchema.Schema.RuntimeModelBlockers.Contains("MissingTable:Courses") &&
                finalSchema.Schema.RuntimeModelBlockers.Contains("MissingColumn:CourseClasses.CourseId") &&
                finalSchema.Schema.RuntimeModelBlockers.Contains("MissingModelColumn:FeePlans.ArchivedCourseId") &&
                finalSchema.Schema.RuntimeModelBlockers.Contains("MissingModelForeignKey:InvoiceLineItems.FK_InvoiceLineItems_FeePlans_FeePlanId"),
                "SQL rehearsal does not certify incompatible runtime model");
            try
            {
                await ProgramSchemaCompatibility.RequireLegacyCompatibleAsync(db, ct);
                throw new InvalidOperationException("PC06E legacy startup accepted final schema.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("legacy startup refused", StringComparison.Ordinal)) { }
            // Resolve the actual application registration rather than constructing a candidate
            // context manually. The fixture shares the old connection only for the SQL gate.
            var runtimeServices = new ServiceCollection();
            var runtimeConfiguration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = db.Database.GetDbConnection().ConnectionString }).Build();
            runtimeServices.AddInfrastructure(runtimeConfiguration);
            await using (var runtimeProvider = runtimeServices.BuildServiceProvider())
            await using (var runtimeScope = runtimeProvider.CreateAsyncScope())
            {
                var runtime = runtimeScope.ServiceProvider.GetRequiredService<AppDbContext>();
                Require(runtime is FinalProgramDbContext &&
                    runtime.Model.FindEntityType(typeof(Course)) is null &&
                    runtime.Model.FindEntityType(typeof(CoursePublicProfile)) is null &&
                    !runtime.Database.HasPendingModelChanges(),
                    "normal API DI resolves final model with no Course mapping or snapshot drift");
            }
            await ProgramSchemaCompatibility.RequireFinalPhysicalCompatibleAsync(db, ct);
            try
            {
                await ProgramSchemaCompatibility.RequireFinalCompatibleAsync(db, ct);
                throw new InvalidOperationException("PC06E unrecorded final schema accepted.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("final startup refused", StringComparison.Ordinal)) { }
            await tx.RollbackToSavepointAsync("pc06c_final_schema", ct);
            await ProgramSchemaCompatibility.RequireLegacyCompatibleAsync(db, ct);
            try
            {
                await ProgramSchemaCompatibility.RequireFinalCompatibleAsync(db, ct);
                throw new InvalidOperationException("PC06E final startup accepted legacy schema.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("final startup refused", StringComparison.Ordinal)) { }
            Console.WriteLine("PC06E_RUNTIME_SCHEMA_GATE_COMPLETE: incompatible legacy binary rejected; restored schema accepted");
            db.ChangeTracker.Clear();
            Require(LegacyCutover.Fingerprint(await LegacyCutover.ReadAsync(db, ct)) == review.SourceFingerprint &&
                await ArchiveCount() == 0, "DDL and data rollback exactly restore the legacy model");
            Console.WriteLine("PC06C_FINAL_SCHEMA_REHEARSAL_COMPLETE: restricted DDL, historical IDs, immutable scope, FK parity, rollback");

            var staged = await ReviewedCutover.StageAsync(db, review, ct);
            Require(staged.FeeCopies == 1 && staged.WeightCopies == 1 && staged.DraftProfiles == 1 &&
                staged.GrammarLinks == 1 && staged.ArchivedRows == await ArchiveCount(), "complete reviewed transfer");
            db.ChangeTracker.Clear();
            var target = await db.AcademicPrograms.AsNoTracking().SingleAsync(x => x.Id == program.Id, ct);
            var mapped = await db.GrammarLessons.AsNoTracking().SingleAsync(x => x.Id == lesson.Id, ct);
            Require(!target.PublicIsPublished && target.PublicShortDescription == profile.ShortDescription &&
                target.PublicDescription == profile.Description && target.PublicHighlights == profile.Highlights,
                "exact draft content, never automatically published");
            Require(mapped.RelatedProgramId == program.Id && mapped.RelatedCourseId == course.Id,
                "new grammar link with old link intact");
            Require(await db.CourseClasses.AnyAsync(x => x.Id == cls.Id && x.CourseId == course.Id, ct) &&
                await db.CoursePublicProfiles.AnyAsync(x => x.Id == profile.Id && x.IsPublished, ct) &&
                await db.NotificationBroadcasts.AnyAsync(x => x.Id == audience.Id && x.Audience == BroadcastAudience.Course &&
                    x.TargetId == course.Id, ct), "operational legacy links and audience identity unchanged");
            var feeCopy = await db.FeePlans.SingleAsync(x => x.ClassId == cls.Id, ct);
            var weightCopy = await db.GradebookWeightPolicies.SingleAsync(x => x.ClassId == cls.Id, ct);
            Require(feeCopy.Amount == fee.Amount && feeCopy.Title == fee.Title &&
                weightCopy.AttendancePercent == weight.AttendancePercent && weightCopy.HomeworkPercent == weight.HomeworkPercent &&
                weightCopy.QuizzesPercent == weight.QuizzesPercent, "exact inherited copies");
            var provenance = await db.Database.SqlQueryRaw<string>("""
                SELECT "SourceKind" || ':' || ("Payload"->>'SourceId') || ':' || ("Payload"->>'CopyId') AS "Value"
                FROM public."LegacyCourseCutoverArchive" WHERE "SourceKind" IN ('FeeCopy','WeightCopy')
                """).ToArrayAsync(ct);
            Require(provenance.Contains($"FeeCopy:{fee.Id}:{feeCopy.Id}") &&
                provenance.Contains($"WeightCopy:{weight.Id}:{weightCopy.Id}"), "durable original-to-copy provenance");
            var after = await LegacyCutover.ReadAsync(db, ct);
            var afterReview = review with { SourceFingerprint = LegacyCutover.Fingerprint(after) };
            try
            {
                await ReviewedCutover.StageAsync(db, afterReview, ct);
                throw new InvalidOperationException("PC05B duplicate staging succeeded.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Existing archive requires reconciliation", StringComparison.Ordinal)) { }
            Require(await ArchiveCount() == staged.ArchivedRows, "existing archive unchanged on second stage");
            await tx.RollbackAsync(ct);
        }
        db.ChangeTracker.Clear();
        Require(LegacyCutover.Fingerprint(await LegacyCutover.ReportAsync(db, settings.Database, ct)) == baseline &&
            await db.Database.SqlQueryRaw<int>("""SELECT count(*)::integer AS "Value" FROM public."LegacyCourseCutoverArchive" """).SingleAsync(ct) == 0,
            "source rows and archive restored after rollback");
        Console.WriteLine("PC05B_REVIEWED_TRANSFER_REHEARSAL_COMPLETE");

        // This is the last operation on the disposable restore. Exercise the actual
        // commit path after all rollback and negative fixtures have completed.
        var emptyReview = new CutoverReview(baseline, [], [], []);
        var emptyRoutes = new RouteReview(baseline, baselineSchema.Reconciliation.Staging.ReviewFingerprint, []);
        var persisted = await ReviewedCutover.ApplyFinalSchemaToDisposableRestoreAsync(db, settings.Database, emptyReview, emptyRoutes, ct);
        Require(persisted.Result.Schema.FinalModelCompatible && persisted.Result.Schema.SourceAndFinancialParity,
            "persistent reviewed final cutover preserved final model and data");
        await using var finalDb = new FinalProgramDbContext(new DbContextOptionsBuilder<FinalProgramDbContext>()
            .UseNpgsql(connectionString).Options);
        await ProgramSchemaCompatibility.RequireFinalCompatibleAsync(finalDb, ct);
        Require((await finalDb.Database.GetAppliedMigrationsAsync(ct)).Contains(ProgramSchemaCompatibility.FinalMigrationId) &&
            finalDb.Database.GetMigrations().Contains(ProgramSchemaCompatibility.FinalMigrationId) &&
            !(await finalDb.Database.GetPendingMigrationsAsync(ct)).Any() &&
            !finalDb.Database.HasPendingModelChanges(),
            "persisted final schema and EF migration history agree");
        Require(await finalDb.Users.CountAsync(ct) == await db.Users.CountAsync(ct),
            "user records remain readable after committed physical cutover");
        Console.WriteLine("PC06E_PERSISTED_FINAL_MIGRATION_COMPLETE: final model, physical schema and history");
    }
}
