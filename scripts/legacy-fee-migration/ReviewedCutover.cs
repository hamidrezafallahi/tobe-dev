using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Tobe.LegacyFees;

public sealed record ProfileDecision(int ProfileId, int ProgramId, bool CopyAsDraft);
public sealed record GrammarDecision(int LessonId, int? ProgramId);
public sealed record CutoverReview(string SourceFingerprint, ProfileDecision[] Profiles,
    GrammarDecision[] Grammar, int[] ArchivedAudienceIds);
public sealed record StagedCutover(string ReviewFingerprint, int ArchivedRows, int FeeCopies,
    int WeightCopies, int DraftProfiles, int GrammarLinks);

// Default rehearsals accept only the fixed isolated restore. A separate explicitly
// confirmed operator entry point can commit the same reviewed transaction on an
// identified database; no application startup calls this code.
public sealed record ReviewedCutoverTarget
{
    internal ReviewedCutoverTarget(string host, int port, string database)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Contains(',') || port is < 1 or > 65535 ||
            string.IsNullOrWhiteSpace(database))
            throw new InvalidOperationException("An exact single PostgreSQL endpoint and database are required.");
        Host = host;
        Port = port;
        Database = database;
    }
    public string Host { get; }
    public int Port { get; }
    public string Database { get; }

    internal bool Matches(AppDbContext db)
    {
        if (!db.Database.IsNpgsql() || db.Database.GetDbConnection() is not Npgsql.NpgsqlConnection connection)
            return false;
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection.ConnectionString);
        return string.Equals(settings.Host, Host, StringComparison.Ordinal) &&
            settings.Port == Port && string.Equals(settings.Database, Database, StringComparison.Ordinal);
    }
}

public static class ReviewedCutover
{
    private const string DisposableDatabase = "tobe_identity_restore_fixture";

    // NpgsqlConnection.Host may expose the endpoint including its port. Validate
    // the parsed connection settings instead, both before and inside the transaction.
    private static bool IsDisposableTarget(AppDbContext db, string expected)
    {
        if (!string.Equals(expected, DisposableDatabase, StringComparison.Ordinal) ||
            db.Database.ProviderName != "Npgsql.EntityFrameworkCore.PostgreSQL" ||
            db.Database.GetDbConnection() is not Npgsql.NpgsqlConnection connection)
            return false;
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection.ConnectionString);
        return string.Equals(settings.Host, "127.0.0.1", StringComparison.Ordinal)
            && string.Equals(settings.Database, DisposableDatabase, StringComparison.Ordinal);
    }

    public static async Task<ReconciledCutover> RehearseAsync(AppDbContext db, string expected, CutoverReview review,
        CancellationToken ct = default)
    {
        if (!IsDisposableTarget(db, expected))
            throw new InvalidOperationException("Rehearsal requires the fixed disposable restore database.");
        var before = LegacyCutover.Fingerprint(await LegacyCutover.ReportAsync(db, expected, ct));
        ReconciledCutover result;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            try { result = await CutoverReconciliation.RunAsync(db, review, ct); }
            finally
            {
                // Even cancellation and invalid review cannot commit changes.
                await tx.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
            }
        }
        if (LegacyCutover.Fingerprint(await LegacyCutover.ReportAsync(db, expected, ct)) != before)
            throw new InvalidOperationException("Rollback reconciliation failed.");
        return result;
    }

    public static async Task<FinalSchemaResult> RehearseFinalSchemaAsync(AppDbContext db, string expected,
        CutoverReview review, CancellationToken ct = default)
    {
        if (!IsDisposableTarget(db, expected))
            throw new InvalidOperationException("Rehearsal requires the fixed disposable restore database.");
        var before = LegacyCutover.Fingerprint(await LegacyCutover.ReportAsync(db, expected, ct));
        FinalSchemaResult result;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            try { result = await FinalSchemaRehearsal.RunAsync(db, review, ct); }
            finally
            {
                await tx.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
            }
        }
        // Verify old model and source are usable again after transactional DDL rollback.
        if (LegacyCutover.Fingerprint(await LegacyCutover.ReportAsync(db, expected, ct)) != before)
            throw new InvalidOperationException("Final schema rollback reconciliation failed.");
        return result;
    }

    /// <summary>Persist the reviewed physical cutover only on the fixed disposable restore.
    /// No production target is accepted; this is not deployment authorization.</summary>
    public static async Task<(FinalSchemaResult Result, LegacyRouteManifest Routes)> ApplyFinalSchemaToDisposableRestoreAsync(
        AppDbContext db, string expected, CutoverReview review, RouteReview routeReview, CancellationToken ct = default)
    {
        if (!IsDisposableTarget(db, expected))
            throw new InvalidOperationException("Persistent rehearsal requires the fixed disposable restore database.");

        return await ApplyFinalSchemaAsync(db, review, routeReview, null, ct);
    }

    /// <summary>Explicit operator-only release path. The caller must have verified the
    /// backup/restore and approved both reviews; this method revalidates the live source,
    /// exact endpoint, migration inventory and all integrity gates before commit.</summary>
    public static Task<(FinalSchemaResult Result, LegacyRouteManifest Routes)> ApplyReviewedFinalSchemaAsync(
        AppDbContext db, string expectedHost, int expectedPort, string expectedDatabase,
        CutoverReview review, RouteReview routeReview, CancellationToken ct = default)
    {
        var target = new ReviewedCutoverTarget(expectedHost, expectedPort, expectedDatabase);
        if (!target.Matches(db))
            throw new InvalidOperationException("Explicit reviewed cutover target does not match the connection.");
        return ApplyFinalSchemaAsync(db, review, routeReview, target, ct);
    }

    /// <summary>Install the complete historical schema only on a verified empty
    /// database, then retire Course before the normal API can seed anything.</summary>
    public static async Task InitializeEmptyFinalSchemaAsync(
        AppDbContext db, string expectedHost, int expectedPort, string expectedDatabase,
        CancellationToken ct = default)
    {
        var target = new ReviewedCutoverTarget(expectedHost, expectedPort, expectedDatabase);
        if (!target.Matches(db))
            throw new InvalidOperationException("Explicit fresh database target does not match the connection.");

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            // Dedicated database only. Never use EnsureCreated or infer an existing
            // application's history. An interrupted historical bootstrap is not empty.
            var empty = await db.Database.SqlQueryRaw<bool>("""
                SELECT NOT EXISTS (
                    SELECT 1 FROM pg_catalog.pg_class c
                    JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    WHERE n.nspname NOT IN ('pg_catalog','information_schema')
                        AND n.nspname NOT LIKE 'pg_%'
                        AND c.relkind IN ('r','p','v','m','S','f')
                ) AS "Value"
                """).SingleAsync(ct);
            var actual = await db.Database.SqlQueryRaw<string>("SELECT current_database() AS \"Value\"").SingleAsync(ct);
            if (!empty || !string.Equals(actual, expectedDatabase, StringComparison.Ordinal))
                throw new InvalidOperationException("Fresh installation requires an empty, explicitly identified database.");
            if (db.Database.GetMigrations().LastOrDefault() != ProgramSchemaCompatibility.ReviewedLegacyHead ||
                db.Database.HasPendingModelChanges())
                throw new InvalidOperationException("Fresh installation requires the reviewed historical migration inventory.");

            await db.GetService<IMigrator>().MigrateAsync(ProgramSchemaCompatibility.ReviewedLegacyHead, ct);
            if (await db.Users.IgnoreQueryFilters().AnyAsync(ct) ||
                await db.AcademicPrograms.IgnoreQueryFilters().AnyAsync(ct) ||
                await db.CourseClasses.IgnoreQueryFilters().AnyAsync(ct) ||
                await db.Courses.IgnoreQueryFilters().AnyAsync(ct) ||
                await db.CoursePublicProfiles.IgnoreQueryFilters().AnyAsync(ct))
                throw new InvalidOperationException("Fresh installation unexpectedly contains operational data; use explicit review.");

            var source = await LegacyCutover.ReportAsync(db, expectedDatabase, ct);
            if (!source.CanPrepare || source.Profiles.Length != 0 || source.Grammar.Length != 0 || source.Audiences.Length != 0)
                throw new InvalidOperationException("Fresh database is not eligible for an empty cutover review.");
            var review = new CutoverReview(LegacyCutover.Fingerprint(source), [], [], []);
            var routes = new RouteReview(review.SourceFingerprint, ReviewFingerprint(review), []);
            await ApplyFinalSchemaAsync(db, review, routes, target, ct);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static string ReviewFingerprint(CutoverReview review)
    {
        var canonical = review with { Profiles = review.Profiles.OrderBy(x => x.ProfileId).ToArray(),
            Grammar = review.Grammar.OrderBy(x => x.LessonId).ToArray(), ArchivedAudienceIds = review.ArchivedAudienceIds.Order().ToArray() };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical))).ToLowerInvariant();
    }

    private static async Task<(FinalSchemaResult Result, LegacyRouteManifest Routes)> ApplyFinalSchemaAsync(
        AppDbContext db, CutoverReview review, RouteReview routeReview, ReviewedCutoverTarget? target, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        try
        {
            var result = await FinalSchemaRehearsal.RunAsync(db, review, ct, target);
            var routes = ReviewedRouteManifest.Build(review, result.Reconciliation, routeReview);
            if (!result.Schema.FinalModelCompatible || !result.Schema.SourceAndFinancialParity ||
                !result.Schema.ForeignKeysPreserved || !result.Schema.HistoricalRowsImmutable)
                throw new InvalidOperationException("PC06C final schema failed: persistent rehearsal integrity gate");
            await ProgramSchemaCompatibility.RequireFinalPhysicalCompatibleAsync(db, ct);
            // Record the reviewed cutover in the same transaction as the data transfer,
            // DDL and all integrity gates. Never stamp an unverified legacy schema.
            var history = db.GetService<IHistoryRepository>();
            var historySql = history.GetInsertScript(new HistoryRow(
                ProgramSchemaCompatibility.FinalMigrationId, ProductInfo.GetVersion()));
            await db.Database.ExecuteSqlRawAsync(historySql, ct);
            await ProgramSchemaCompatibility.RequireFinalCompatibleAsync(db, ct);
            await tx.CommitAsync(ct);
            return (result, routes);
        }
        finally
        {
            db.ChangeTracker.Clear();
            // The transaction is disposed without commit on any failed review or gate.
        }
    }

    internal static async Task LockReconciliationAsync(AppDbContext db, CancellationToken ct, ReviewedCutoverTarget? target = null)
    {
        if (db.Database.CurrentTransaction is null ||
            db.Database.CurrentTransaction.GetDbTransaction().IsolationLevel != IsolationLevel.RepeatableRead ||
            !(target?.Matches(db) ?? IsDisposableTarget(db, DisposableDatabase)))
            throw new InvalidOperationException("Staging requires an approved target and a repeatable-read transaction.");
        await db.Database.ExecuteSqlRawAsync("SET LOCAL search_path = pg_catalog, public", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL row_security = off", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '60s'", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", ct);

        var tables = CutoverReconciliation.ProtectedTables.Concat(new[]
        {
            "CourseClasses", "Programs", "FeePlans", "GradebookWeightPolicies", "GrammarLessons", "LegacyCourseCutoverArchive"
        }).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        // All names are internal, fixed constants, not operator inputs.
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE " +
            string.Join(", ", tables.Select(t => "public.\"" + t + "\"")) +
            " IN SHARE ROW EXCLUSIVE MODE", ct);
        await FeeReportReader.ValidateTargetAsync(db, target?.Database ?? DisposableDatabase, ct);
    }

    public static async Task<StagedCutover> StageAsync(AppDbContext db, CutoverReview review, CancellationToken ct = default, ReviewedCutoverTarget? approvedTarget = null)
    {
        if (review.Profiles is null || review.Grammar is null || review.ArchivedAudienceIds is null)
            throw new InvalidOperationException("Explicit review arrays required.");
        await LockReconciliationAsync(db, ct, approvedTarget);
        var fresh = await LegacyCutover.ReadAsync(db, ct);
        if (!string.Equals(LegacyCutover.Fingerprint(fresh), review.SourceFingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException("Cutover review is stale.");
        if (fresh.Blockers.Any(x => x.Code == "ExistingArchiveRequiresReconciliation"))
            throw new InvalidOperationException("Existing archive requires reconciliation; never overwrite it.");
        if (!fresh.Fees.CanPrepare || fresh.Blockers.Any(x => x.Code is not
            ("PublicProfileArchiveAndMappingReview" or "GrammarProgramMappingReview" or "HistoricalCourseAudienceArchiveReview")))
            throw new InvalidOperationException("Cutover has unresolved structural blockers.");
        static bool Exact(IEnumerable<int> actual, IEnumerable<int> expected) => actual.Order().SequenceEqual(expected.Order());
        if (!Exact(review.Profiles.Select(x => x.ProfileId), fresh.Profiles.Select(x => x.Id))
            || !Exact(review.Grammar.Select(x => x.LessonId), fresh.Grammar.Select(x => x.Id))
            || !Exact(review.ArchivedAudienceIds, fresh.Audiences.Select(x => x.Id)))
            throw new InvalidOperationException("Review must cover each source exactly once.");
        if (await db.Database.SqlQueryRaw<int>("""
            SELECT count(*)::integer AS "Value" FROM public."LegacyCourseCutoverArchive"
            """).SingleAsync(ct) != 0)
            throw new InvalidOperationException("Existing archive requires reconciliation; never overwrite it.");
        var courses = await db.Courses.IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(x => x.Id, ct);
        var programs = await db.AcademicPrograms.IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(x => x.Id, ct);
        var profiles = await db.CoursePublicProfiles.IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(x => x.Id, ct);
        var lessons = await db.GrammarLessons.IgnoreQueryFilters().AsNoTracking().Where(x => x.RelatedCourseId.HasValue)
            .ToDictionaryAsync(x => x.Id, ct);
        var languages = await db.ContentLanguages.AsNoTracking().ToDictionaryAsync(x => x.Id, ct);
        var draftByProgram = new Dictionary<int, CoursePublicProfile>();
        foreach (var decision in review.Profiles)
        {
            var profile = profiles[decision.ProfileId];
            var course = courses[profile.CourseId];
            if (course.ProgramId != decision.ProgramId || !programs.ContainsKey(decision.ProgramId))
                throw new InvalidOperationException("Profile target must be its owning program.");
            if (!decision.CopyAsDraft) continue; // full source is archived, never merged automatically
            var target = programs[decision.ProgramId];
            if (profile.IsDeleted || !profile.IsActive || course.IsDeleted || !course.IsActive || profile.SortOrder < 0 || target.IsDeleted || !target.IsActive ||
                target.PublicIsPublished || target.PublicSortOrder != 0 || target.PublicLanguage is not null ||
                target.PublicShortDescription is not null || target.PublicDescription is not null ||
                target.PublicHighlights is not null || target.PublicAudience is not null || target.PublicImageUrl is not null ||
                !draftByProgram.TryAdd(target.Id, profile))
                throw new InvalidOperationException("Profile copy would overwrite existing, ambiguous or unavailable content.");
        }
        foreach (var decision in review.Grammar)
        {
            var lesson = lessons[decision.LessonId];
            if (decision.ProgramId is null && lesson.IsDeleted) continue; // explicit archive-only for deleted lesson
            if (decision.ProgramId is not int p || !programs.TryGetValue(p, out var program) ||
                lesson.IsDeleted || program.IsDeleted || !program.IsActive ||
                !courses.TryGetValue(lesson.RelatedCourseId!.Value, out var course) || course.IsDeleted || course.ProgramId != p ||
                (lesson.RelatedProgramId.HasValue && lesson.RelatedProgramId != p) ||
                !languages.TryGetValue(lesson.LanguageId, out var language) ||
                !string.Equals(lesson.Level.Trim(), course.LevelCode.Trim(), StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(language.Name.Trim(), (draftByProgram.GetValueOrDefault(p)?.Language ?? program.PublicLanguage)?.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Grammar mapping requires the owning program and compatible reviewed language and level.");
        }

        // All review choices are validated before the first write. The source fingerprint and ordered
        // choices together identify the archive. Original rows are never removed or overwritten.
        var fingerprint = ReviewFingerprint(review);
        var prepared = fresh with { Blockers = [] };
        var (fees, weights) = LegacyCutover.Prepare(prepared, LegacyCutover.Fingerprint(prepared));
        var archived = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public."LegacyCourseCutoverArchive" ("SourceKind","SourceId","ReviewFingerprint","Payload")
            SELECT 'Course', t."Id", {fingerprint}, to_jsonb(t) FROM public."Courses" t
            UNION ALL SELECT 'Class', t."Id", {fingerprint}, to_jsonb(t) FROM public."CourseClasses" t WHERE t."CourseId" IS NOT NULL
            UNION ALL SELECT 'FeePlan', t."Id", {fingerprint}, to_jsonb(t) FROM public."FeePlans" t WHERE t."CourseId" IS NOT NULL
            UNION ALL SELECT 'WeightPolicy', t."Id", {fingerprint}, to_jsonb(t) FROM public."GradebookWeightPolicies" t WHERE t."CourseId" IS NOT NULL
            UNION ALL SELECT 'PublicProfile', t."Id", {fingerprint}, to_jsonb(t) FROM public."CoursePublicProfiles" t
            UNION ALL SELECT 'GrammarLink', t."Id", {fingerprint},
                jsonb_build_object('CourseId',t."RelatedCourseId",'ProgramId',t."RelatedProgramId",'Slug',t."Slug",'LanguageId',t."LanguageId",'Level',t."Level",'Deleted',t."IsDeleted")
                FROM public."GrammarLessons" t WHERE t."RelatedCourseId" IS NOT NULL
            UNION ALL SELECT 'Audience', t."Id", {fingerprint},
                jsonb_build_object('Audience',t."Audience",'TargetId',t."TargetId",'TargetName',t."TargetName",'Deleted',t."IsDeleted")
                FROM public."NotificationBroadcasts" t WHERE t."Audience"='Course'
            """, ct);
        foreach (var (programId, profile) in draftByProgram.OrderBy(x => x.Key))
        {
            var program = await db.AcademicPrograms.SingleAsync(x => x.Id == programId, ct);
            program.UpdatePublicProfile(profile.Language, profile.ShortDescription, profile.Description,
                profile.Highlights, profile.Audience, profile.ImageUrl, false, profile.SortOrder);
        }
        db.FeePlans.AddRange(fees);
        db.GradebookWeightPolicies.AddRange(weights);
        await db.SaveChangesAsync(ct);
        foreach (var decision in review.Grammar.Where(x => x.ProgramId.HasValue))
            if (await db.GrammarLessons.Where(x => x.Id == decision.LessonId)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.RelatedProgramId, decision.ProgramId), ct) != 1)
                throw new InvalidOperationException("Grammar source changed during staging.");
        // Persist approved decisions and exact original-to-copy identifiers separately from source rows.
        foreach (var decision in review.Profiles)
            archived += await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public."LegacyCourseCutoverArchive" ("SourceKind","SourceId","ReviewFingerprint","Payload")
                VALUES ('ProfileDecision',{decision.ProfileId},{fingerprint},jsonb_build_object('ProgramId',{decision.ProgramId},'CopyAsDraft',{decision.CopyAsDraft}))
                """, ct);
        foreach (var decision in review.Grammar)
            archived += await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public."LegacyCourseCutoverArchive" ("SourceKind","SourceId","ReviewFingerprint","Payload")
                VALUES ('GrammarDecision',{decision.LessonId},{fingerprint},jsonb_build_object('ProgramId',CAST({decision.ProgramId} AS integer)))
                """, ct);
        foreach (var fee in fees)
        {
            var source = fresh.Fees.Classes.Single(x => x.ClassId == fee.ClassId);
            archived += await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public."LegacyCourseCutoverArchive" ("SourceKind","SourceId","ReviewFingerprint","Payload")
                VALUES ('FeeCopy',{source.ClassId},{fingerprint},jsonb_build_object('SourceId',CAST({source.LegacyFeeId} AS integer),'CopyId',{fee.Id}))
                """, ct);
        }
        foreach (var weight in weights)
        {
            var source = fresh.Weights.Single(x => x.ClassId == weight.ClassId);
            archived += await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public."LegacyCourseCutoverArchive" ("SourceKind","SourceId","ReviewFingerprint","Payload")
                VALUES ('WeightCopy',{source.ClassId},{fingerprint},jsonb_build_object('SourceId',CAST({source.SourcePolicyId} AS integer),'CopyId',{weight.Id}))
                """, ct);
        }
        // Detachment, removal, redirects and activation are not part of staging. Existing consumers
        // still need legacy links until reconciliation and the coordinated cutover.
        return new(fingerprint, archived, fees.Length, weights.Length, draftByProgram.Count,
            review.Grammar.Count(x => x.ProgramId.HasValue));
    }
}
