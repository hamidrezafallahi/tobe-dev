using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Tobe.LegacyFees;

public sealed record CutoverClass(int Id, int? CourseId, int? ProgramId, int? CandidateProgramId,
    bool Deleted, int? Count, int? Duration, string Level, string? Syllabus);
public sealed record CutoverWeight(int Id, int? ClassId, int? CourseId, bool Deleted, bool Active,
    int Attendance, int Homework, int Quizzes);
public sealed record WeightDecision(int ClassId, int? SourcePolicyId, string Action,
    int Attendance, int Homework, int Quizzes);
public sealed record ProfileReview(int Id, int CourseId, string Language, bool Published, bool Deleted);
public sealed record GrammarReview(int Id, int CourseId, int LanguageId, string Level, string Slug, bool Deleted, int? RelatedProgramId);
public sealed record AudienceArchive(int Id, int? TargetId, string? TargetName, bool Deleted);
public sealed record CutoverManifest(int Version, string[] ForeignKeys, FeeMigrationReport Fees,
    CutoverClass[] Classes, CutoverWeight[] WeightRows, WeightDecision[] Weights,
    ProfileReview[] Profiles, GrammarReview[] Grammar, AudienceArchive[] Audiences,
    string[] RowDigests, MigrationIssue[] Blockers)
{
    public bool CanPrepare => Blockers.Length == 0 && Fees.CanPrepare;
}

// Preparation only. No operational apply endpoint, schema change, or destructive SQL.
public static class LegacyCutover
{
    private static readonly string[] ExpectedForeignKeys =
    [
        "public.CourseClasses.CourseId:r",
        "public.CoursePublicProfiles.CourseId:c",
        "public.FeePlans.CourseId:r",
        "public.GradebookWeightPolicies.CourseId:r",
        "public.GrammarLessons.RelatedCourseId:n"
    ];

    public static async Task<CutoverManifest> ReportAsync(AppDbContext db, string expected, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(expected) || db.Database.ProviderName != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new InvalidOperationException("Explicit PostgreSQL database identity required.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL search_path = pg_catalog, public", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL row_security = off", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '60s'", ct);
        await FeeReportReader.ValidateTargetAsync(db, expected, ct);
        var report = await ReadAsync(db, ct);
        await tx.RollbackAsync(ct);
        return report;
    }

    // Same snapshot as the fee planner. Used by the rollback-only PostgreSQL rehearsal.
    public static async Task<CutoverManifest> ReadAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A consistent database transaction is required.");
        var keys = (await db.Database.SqlQueryRaw<string>("""
            SELECT concat(n.nspname, '.', t.relname, '.', coalesce(a.attname, '?'), ':',
                c.confdeltype, CASE WHEN cardinality(c.conkey)=1 AND cardinality(c.confkey)=1
                    AND b.attname='Id' AND c.convalidated THEN '' ELSE ':invalid' END) AS "Value"
            FROM pg_catalog.pg_constraint c
            JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
            JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
            LEFT JOIN pg_catalog.pg_attribute a ON a.attrelid=c.conrelid AND a.attnum=c.conkey[1]
            LEFT JOIN pg_catalog.pg_attribute b ON b.attrelid=c.confrelid AND b.attnum=c.confkey[1]
            WHERE c.contype='f' AND c.confrelid='public."Courses"'::regclass
            """).ToArrayAsync(ct)).Order(StringComparer.Ordinal).ToArray();
        var fees = FeeMigrationPlanner.Analyze(await FeeSnapshotReader.ReadAsync(db, ct));
        var classes = await db.CourseClasses.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new CutoverClass(x.Id, x.CourseId, x.ProgramId, x.ProgramId,
                x.IsDeleted, x.PlannedSessionCount, x.SessionDurationMinutes, x.Level, x.SyllabusSummary)).ToArrayAsync(ct);
        var weights = await db.GradebookWeightPolicies.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new CutoverWeight(x.Id, x.ClassId, x.CourseId, x.IsDeleted, x.IsActive,
                x.AttendancePercent, x.HomeworkPercent, x.QuizzesPercent)).ToArrayAsync(ct);
        var profiles = await db.CoursePublicProfiles.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new ProfileReview(x.Id, x.CourseId, x.Language, x.IsPublished, x.IsDeleted)).ToArrayAsync(ct);
        var grammar = await db.GrammarLessons.IgnoreQueryFilters().AsNoTracking().Where(x => x.RelatedCourseId.HasValue)
            .OrderBy(x => x.Id).Select(x => new GrammarReview(x.Id, x.RelatedCourseId!.Value,
                x.LanguageId, x.Level, x.Slug, x.IsDeleted, x.RelatedProgramId)).ToArrayAsync(ct);
        var audiences = await db.NotificationBroadcasts.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Audience == BroadcastAudience.Course).OrderBy(x => x.Id)
            .Select(x => new AudienceArchive(x.Id, x.TargetId, x.TargetName, x.IsDeleted)).ToArrayAsync(ct);
        // Bind review to full source rows without exporting lesson bodies, broadcast bodies or user records.
        var digests = await db.Database.SqlQueryRaw<string>("""
            SELECT concat(v.name, ':', v.digest) AS "Value" FROM (VALUES
                ('courses', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."Courses" t)),
                ('programs', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."Programs" t)),
                ('classes', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."CourseClasses" t)),
                ('profiles', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."CoursePublicProfiles" t)),
                ('grammar', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."GrammarLessons" t WHERE t."RelatedCourseId" IS NOT NULL)),
                ('audiences', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."NotificationBroadcasts" t WHERE t."Audience"='Course')),
                ('weights', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."GradebookWeightPolicies" t)),
                ('fees', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."FeePlans" t)),
                ('invoices', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."Invoices" t)),
                ('invoice-lines', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."InvoiceLineItems" t)),
                ('payments', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."PaymentRecords" t)),
                ('terms', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."AcademicTerms" t)),
                ('languages', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."Id")::text,'[]'),'UTF8')),'hex') FROM public."ContentLanguages" t)),
                ('archive', (SELECT encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY t."SourceKind",t."SourceId")::text,'[]'),'UTF8')),'hex') FROM public."LegacyCourseCutoverArchive" t))
            ) v(name,digest)
            """).ToArrayAsync(ct);
        var protectedEvidence = await CutoverReconciliation.ReadProtectedAsync(db, ct);
        digests = digests.Concat(protectedEvidence.Select(x => $"integrity:{x.Table}:{x.Rows}:{x.Sha256}")).ToArray();
        var issues = new List<MigrationIssue>();
        if (await db.Database.SqlQueryRaw<bool>("""
            SELECT EXISTS (SELECT 1 FROM public."LegacyCourseCutoverArchive") AS "Value"
            """).SingleAsync(ct))
            issues.Add(new("ExistingArchiveRequiresReconciliation", []));
        void Issue(string code, int id) => issues.Add(new(code, [id]));
        if (!keys.SequenceEqual(ExpectedForeignKeys.Order(StringComparer.Ordinal)))
            issues.Add(new("UnexpectedCourseForeignKeys", []));
        var courses = fees.Snapshot.Courses.ToDictionary(x => x.Id);
        var programs = fees.Snapshot.Programs.ToDictionary(x => x.Id);
        classes = classes.Select(x => x with { CandidateProgramId = x.CourseId is int c && courses.TryGetValue(c, out var course)
            ? course.ProgramId : x.ProgramId }).ToArray();
        foreach (var x in classes)
        {
            if (x.CandidateProgramId is not int p || !programs.TryGetValue(p, out var program) || program.Deleted
                || x.CourseId is int c && (!courses.TryGetValue(c, out var course) || course.Deleted || x.ProgramId != course.ProgramId))
                Issue("ClassMappingNeedsReview", x.Id);
            if (x.Count is null or < 1 || x.Duration is null or < 15 or > 240)
                Issue("ClassPlanNeedsReview", x.Id);
            if (x.Deleted && x.CourseId.HasValue)
                Issue("DeletedClassArchiveNeedsReview", x.Id);
        }
        foreach (var w in weights.Where(x => !x.Deleted))
            if (w.ClassId.HasValue == w.CourseId.HasValue || !w.Active ||
                w.Attendance < 0 || w.Homework < 0 || w.Quizzes < 0 ||
                (long)w.Attendance + w.Homework + w.Quizzes != 100)
                Issue("WeightPolicyNeedsReview", w.Id);
        var decisions = new List<WeightDecision>();
        foreach (var x in classes.Where(x => !x.Deleted && x.CourseId.HasValue))
        {
            var own = weights.Where(w => w.ClassId == x.Id).ToArray();
            var ownLive = own.Where(w => !w.Deleted).ToArray();
            var inherited = weights.Where(w => w.CourseId == x.CourseId && !w.Deleted).ToArray();
            if (ownLive.Length > 1 || inherited.Length > 1)
            {
                Issue("AmbiguousWeightPolicy", x.Id);
                continue;
            }
            var source = ownLive.SingleOrDefault() ?? inherited.SingleOrDefault();
            var action = ownLive.Length == 1 ? "KeepClass" : source is null ? "KeepDefault" : "CopyCourse";
            // The existing unique index also covers soft-deleted class policies.
            if (action == "CopyCourse" && own.Length != 0)
                Issue("DeletedClassWeightOccupiesUniqueSlot", x.Id);
            decisions.Add(new(x.Id, source?.Id, action, source?.Attendance ?? GradebookPolicy.AttendancePercent,
                source?.Homework ?? GradebookPolicy.HomeworkPercent, source?.Quizzes ?? GradebookPolicy.QuizzesPercent));
        }
        // Explicit review is required even for one profile or lesson: no automatic publishing or loss.
        foreach (var p in profiles) Issue("PublicProfileArchiveAndMappingReview", p.Id);
        foreach (var g in grammar) Issue("GrammarProgramMappingReview", g.Id);
        foreach (var a in audiences) Issue("HistoricalCourseAudienceArchiveReview", a.Id);
        return new(3, keys, fees, classes, weights, decisions.ToArray(), profiles, grammar, audiences,
            digests.Order(StringComparer.Ordinal).ToArray(),
            issues.OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Ids.FirstOrDefault()).ToArray());
    }

    public static string Fingerprint(CutoverManifest manifest) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(manifest))).ToLowerInvariant();

    // Call with the fresh, transaction-bound manifest. The same fingerprint gates both sets of copies.
    public static (FeePlan[] Fees, GradebookWeightPolicy[] Weights) Prepare(CutoverManifest fresh,
        string reviewedFingerprint, int? actorId = null)
    {
        if (!string.Equals(Fingerprint(fresh), reviewedFingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException("Cutover review is stale.");
        if (!fresh.CanPrepare)
            throw new InvalidOperationException("Cutover has unresolved blockers.");
        return (FeeMigrationPlanner.PrepareOverrides(fresh.Fees.Snapshot, FeeMigrationPlanner.Fingerprint(fresh.Fees), actorId),
            fresh.Weights.Where(x => x.Action == "CopyCourse").Select(x => GradebookWeightPolicy.ForClass(
                x.ClassId, x.Attendance, x.Homework, x.Quizzes, actorId)).ToArray());
    }
}
