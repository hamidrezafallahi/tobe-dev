using System.Text.Json;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tobe.LegacyFees;

public sealed record TableEvidence(string Table, long Rows, string Sha256);
public sealed record FinancialTotal(string Kind, string Currency, bool Deleted, long Rows, decimal Amount);
public sealed record IntegrityEvidence(TableEvidence[] ProtectedTables, FinancialTotal[] FinancialTotals,
    long ProgramRows, long ClassRows, int VerifiedClasses,
    int DetachedClasses, int ArchivedSourceRows, int VerifiedCopies, bool RuntimeFeeParity,
    bool RuntimeGradeWeightParity, bool PublicDraftAndGrammarParity, bool RelationshipsAndDuplicatesValid);
public sealed record ReconciledCutover(StagedCutover Staging, IntegrityEvidence Integrity, PublicVisibilityEvidence Readiness);

public static class CutoverReconciliation
{
    // All current academic, financial and public-content tables that staging must not change.
    // Includes soft-deleted rows and historical records, not just active/query-filtered rows.
    internal static readonly string[] ProtectedTables =
    [
        "AcademicTerms", "Courses", "CoursePublicProfiles", "ContentLanguages",
        "ClassEnrollments", "EnrollmentStatusChanges", "ClassSchedules", "ClassSessionOccurrences",
        "AttendanceRecords", "LiveSessions", "LiveSessionParticipants", "LiveSessionAgendaItems",
        "SessionRecordings", "SessionFeedbacks", "SessionGrammarItems", "SessionVocabularyItems",
        "StudentGrammarLessons", "StudentWords", "ClassMaterials", "LibraryItems", "ClassModules",
        "ClassModuleItems", "ModuleItemCompletions", "ClassAssignments", "AssignmentSubmissions",
        "ClassQuizzes", "QuizQuestions", "QuizChoices", "QuizAttempts", "QuizAttemptAnswers",
        "QuestionBankItems", "QuestionBankChoices", "Certificates", "ClassAnnouncements",
        "ChatMessages", "WaitlistEntries", "MidcourseSurveys", "SurveyQuestions", "SurveySubmissions",
        "PlacementTests", "PlacementQuestions", "PlacementChoices", "PlacementAttempts",
        "PlacementAttemptAnswers", "PlacementRequests", "GrammarPracticeQuestions", "Articles",
        "ArticleTags", "Tags", "VocabularyWords", "NotificationBroadcasts", "InAppNotifications",
        "Invoices", "InvoiceLineItems", "PaymentRecords", "InvoiceDiscountChanges", "InvoiceVoidChanges",
        "CreditNotes", "OnlinePaymentIntents", "AuditLogs", "Users", "Roles",
        "TeacherProfiles", "TeacherProfileLanguages", "Reviews"
    ];

    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
    private static string Table(string name) => "public." + Quote(name);
    private static string Ids(IEnumerable<int> ids) => string.Join(",", ids.DefaultIfEmpty(-1)
        .Select(id => id.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("PC05C reconciliation failed: " + detail);
    }

    // Hash each canonical JSON row first; order the hashes so table order does not affect the result.
    // Only counts and digests leave PostgreSQL, never raw learner or financial records.
    private static string EvidenceSql(string name, string rows) => $"""
        SELECT concat('{name}', ':', count(*), ':',
            encode(sha256(convert_to(coalesce(string_agg(h,'' ORDER BY h),''),'UTF8')),'hex')) AS "Value"
        FROM (SELECT encode(sha256(convert_to(q.payload::text,'UTF8')),'hex') AS h FROM ({rows}) q) d
        """;

    internal static async Task<TableEvidence[]> EvidenceAsync(AppDbContext db,
        IEnumerable<(string Name, string Rows)> queries, CancellationToken ct)
    {
        Require(db.Database.CurrentTransaction is not null, "transaction required");
        var sql = string.Join(" UNION ALL ", queries.Select(q => EvidenceSql(q.Name, q.Rows)));
        var rows = await db.Database.SqlQueryRaw<string>(sql).ToArrayAsync(ct);
        return rows.Select(row =>
        {
            var fields = row.Split(':');
            return new TableEvidence(fields[0], long.Parse(fields[1], System.Globalization.CultureInfo.InvariantCulture), fields[2]);
        }).OrderBy(x => x.Table, StringComparer.Ordinal).ToArray();
    }

    internal static Task<TableEvidence[]> ReadProtectedAsync(AppDbContext db, CancellationToken ct) =>
        EvidenceAsync(db, ProtectedTables.Select(t => (t, $"SELECT to_jsonb(t) AS payload FROM {Table(t)} t")), ct);

    private static Task<TableEvidence[]> ReadMutableAsync(AppDbContext db, CutoverReview review, CancellationToken ct)
    {
        var programIds = Ids(review.Profiles.Where(p => p.CopyAsDraft).Select(p => p.ProgramId));
        var grammarIds = Ids(review.Grammar.Where(g => g.ProgramId.HasValue).Select(g => g.LessonId));
        // Exclude only the reviewed target fields, and exclude copies only via their archived IDs.
        // The entire original fee/weight row, and all unreviewed content fields, remain hashed.
        return EvidenceAsync(db, new (string, string)[]
        {
            ("ClassCore", """SELECT to_jsonb(t)-'CourseId' AS payload FROM public."CourseClasses" t"""),
            ("ClassFull", """SELECT to_jsonb(t) AS payload FROM public."CourseClasses" t"""),
            ("ProgramCore", $"""
                SELECT CASE WHEN t."Id" IN ({programIds}) THEN to_jsonb(t) -
                    ARRAY['PublicLanguage','PublicShortDescription','PublicDescription','PublicHighlights',
                        'PublicAudience','PublicImageUrl','PublicIsPublished','PublicSortOrder','UpdatedAt','UpdatedBy']
                    ELSE to_jsonb(t) END AS payload FROM public."Programs" t
                """),
            ("GrammarCore", $"""
                SELECT CASE WHEN t."Id" IN ({grammarIds}) THEN to_jsonb(t)-'RelatedProgramId'
                    ELSE to_jsonb(t) END AS payload FROM public."GrammarLessons" t
                """),
            ("OriginalFees", """
                SELECT to_jsonb(t) AS payload FROM public."FeePlans" t WHERE NOT EXISTS (
                    SELECT 1 FROM public."LegacyCourseCutoverArchive" a WHERE a."SourceKind"='FeeCopy'
                    AND (a."Payload"->>'CopyId')::integer=t."Id")
                """),
            ("OriginalWeights", """
                SELECT to_jsonb(t) AS payload FROM public."GradebookWeightPolicies" t WHERE NOT EXISTS (
                    SELECT 1 FROM public."LegacyCourseCutoverArchive" a WHERE a."SourceKind"='WeightCopy'
                    AND (a."Payload"->>'CopyId')::integer=t."Id")
                """)
        }, ct);
    }

    private const string SourceRows = """
        SELECT 'Course' AS kind,t."Id" AS id,to_jsonb(t) AS payload FROM public."Courses" t
        UNION ALL SELECT 'Class',t."Id",to_jsonb(t) FROM public."CourseClasses" t WHERE t."CourseId" IS NOT NULL
        UNION ALL SELECT 'FeePlan',t."Id",to_jsonb(t) FROM public."FeePlans" t WHERE t."CourseId" IS NOT NULL
        UNION ALL SELECT 'WeightPolicy',t."Id",to_jsonb(t) FROM public."GradebookWeightPolicies" t WHERE t."CourseId" IS NOT NULL
        UNION ALL SELECT 'PublicProfile',t."Id",to_jsonb(t) FROM public."CoursePublicProfiles" t
        UNION ALL SELECT 'GrammarLink',t."Id",jsonb_build_object('CourseId',t."RelatedCourseId",'ProgramId',t."RelatedProgramId",
            'Slug',t."Slug",'LanguageId',t."LanguageId",'Level',t."Level",'Deleted',t."IsDeleted")
            FROM public."GrammarLessons" t WHERE t."RelatedCourseId" IS NOT NULL
        UNION ALL SELECT 'Audience',t."Id",jsonb_build_object('Audience',t."Audience",'TargetId',t."TargetId",
            'TargetName',t."TargetName",'Deleted',t."IsDeleted") FROM public."NotificationBroadcasts" t WHERE t."Audience"='Course'
        """;

    private static async Task<TableEvidence> ReadArchiveSourcesAsync(AppDbContext db, bool staged, CancellationToken ct)
    {
        var rows = staged ? """
            SELECT "SourceKind" AS kind,"SourceId" AS id,"Payload" AS payload FROM public."LegacyCourseCutoverArchive"
            WHERE "SourceKind" IN ('Course','Class','FeePlan','WeightPolicy','PublicProfile','GrammarLink','Audience')
            """ : SourceRows;
        return (await EvidenceAsync(db, new[] { ("ArchiveSources",
            $"SELECT jsonb_build_array(kind,id,payload) AS payload FROM ({rows}) a") }, ct)).Single();
    }

    private static async Task<FinancialTotal[]> ReadFinancialTotalsAsync(AppDbContext db, CancellationToken ct)
    {
        // Compare historical snapshots, not recomputed fees. Separate soft-deleted rows and currencies.
        var rows = await db.Database.SqlQueryRaw<string>("""
            SELECT jsonb_build_object('Kind',kind,'Currency',currency,'Deleted',deleted,'Rows',n,'Amount',amount)::text AS "Value"
            FROM (
                SELECT 'InvoiceGross' AS kind,"Currency" AS currency,"IsDeleted" AS deleted,count(*) AS n,sum("TotalAmount") AS amount
                    FROM public."Invoices" GROUP BY "Currency","IsDeleted"
                UNION ALL SELECT 'InvoiceDiscount',"Currency","IsDeleted",count(*),sum("DiscountAmount")
                    FROM public."Invoices" GROUP BY "Currency","IsDeleted"
                UNION ALL SELECT 'InvoiceNet',"Currency","IsDeleted",count(*),sum("TotalAmount"-"DiscountAmount")
                    FROM public."Invoices" GROUP BY "Currency","IsDeleted"
                UNION ALL SELECT 'LineSnapshot',i."Currency",l."IsDeleted",count(*),sum(l."LineTotal")
                    FROM public."InvoiceLineItems" l JOIN public."Invoices" i ON i."Id"=l."InvoiceId"
                    GROUP BY i."Currency",l."IsDeleted"
                UNION ALL SELECT 'Payment',i."Currency",p."IsDeleted",count(*),sum(p."Amount")
                    FROM public."PaymentRecords" p JOIN public."Invoices" i ON i."Id"=p."InvoiceId"
                    GROUP BY i."Currency",p."IsDeleted"
                UNION ALL SELECT 'CreditNote',i."Currency",p."IsDeleted",count(*),sum(p."Amount")
                    FROM public."CreditNotes" p JOIN public."Invoices" i ON i."Id"=p."InvoiceId"
                    GROUP BY i."Currency",p."IsDeleted"
            ) totals
            """).ToArrayAsync(ct);
        return rows.Select(x => JsonSerializer.Deserialize<FinancialTotal>(x)!)
            .OrderBy(x => x.Kind, StringComparer.Ordinal).ThenBy(x => x.Currency, StringComparer.Ordinal)
            .ThenBy(x => x.Deleted).ToArray();
    }

    private static Task<TableEvidence[]> ReadStagedFullAsync(AppDbContext db, CancellationToken ct) =>
        EvidenceAsync(db, new[] { "Programs", "GrammarLessons", "FeePlans", "GradebookWeightPolicies", "LegacyCourseCutoverArchive" }
            .Select(t => (t, $"SELECT to_jsonb(t) AS payload FROM {Table(t)} t")), ct);

    private static async Task VerifyRelationshipsAsync(AppDbContext db, CancellationToken ct)
    {
        // Explicit logical keys and cross-parent references not necessarily covered by a single FK.
        var issues = await db.Database.SqlQueryRaw<string>("""
            SELECT 'duplicate-enrollment' AS "Value" WHERE EXISTS (
                SELECT 1 FROM public."ClassEnrollments" GROUP BY "ClassId","StudentUserId" HAVING count(*)>1)
            UNION ALL SELECT 'duplicate-session-start' WHERE EXISTS (
                SELECT 1 FROM public."ClassSessionOccurrences" GROUP BY "ClassId","StartsAtUtc" HAVING count(*)>1)
            UNION ALL SELECT 'duplicate-attendance' WHERE EXISTS (
                SELECT 1 FROM public."AttendanceRecords" GROUP BY "OccurrenceId","StudentUserId" HAVING count(*)>1)
            UNION ALL SELECT 'duplicate-present-participant' WHERE EXISTS (
                SELECT 1 FROM public."LiveSessionParticipants" WHERE "LeftAt" IS NULL AND NOT "IsDeleted"
                GROUP BY "LiveSessionId","UserId" HAVING count(*)>1)
            UNION ALL SELECT 'occurrence-schedule-class-mismatch' WHERE EXISTS (
                SELECT 1 FROM public."ClassSessionOccurrences" o JOIN public."ClassSchedules" s ON s."Id"=o."SourceScheduleId"
                WHERE o."ClassId"<>s."ClassId")
            UNION ALL SELECT 'invoice-enrollment-student-mismatch' WHERE EXISTS (
                SELECT 1 FROM public."Invoices" i JOIN public."ClassEnrollments" e ON e."Id"=i."EnrollmentId"
                WHERE i."StudentUserId"<>e."StudentUserId")
            UNION ALL SELECT 'missing-historical-fee' WHERE EXISTS (
                SELECT 1 FROM public."InvoiceLineItems" l WHERE l."FeePlanId" IS NOT NULL AND NOT EXISTS
                (SELECT 1 FROM public."FeePlans" f WHERE f."Id"=l."FeePlanId"))
            UNION ALL SELECT 'unvalidated-fk:'||c.conname FROM pg_catalog.pg_constraint c
                JOIN pg_catalog.pg_namespace n ON n.oid=c.connamespace
                WHERE n.nspname='public' AND c.contype='f' AND NOT c.convalidated
            """).ToArrayAsync(ct);
        Require(issues.Length == 0, "relational/duplicate checks: " + string.Join(",", issues));

        var actualKeys = (await db.Database.SqlQueryRaw<string>("""
            SELECT t.relname||':'||c.conname AS "Value"
            FROM pg_catalog.pg_constraint c JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
            JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
            WHERE n.nspname='public' AND c.contype='f'
            """).ToArrayAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var core = new HashSet<string>(StringComparer.Ordinal)
        {
            "Courses", "CourseClasses", "ClassEnrollments", "ClassSchedules", "ClassSessionOccurrences",
            "AttendanceRecords", "LiveSessions", "LiveSessionParticipants", "Invoices",
            "InvoiceLineItems", "PaymentRecords", "FeePlans", "GradebookWeightPolicies", "GrammarLessons", "CoursePublicProfiles"
        };
        var missing = db.Model.GetRelationalModel().Tables.Where(t => core.Contains(t.Name))
            .SelectMany(t => t.ForeignKeyConstraints.Select(f => t.Name + ":" + f.Name))
            .Where(name => !actualKeys.Contains(name)).ToArray();
        Require(missing.Length == 0, "missing expected core foreign keys: " + string.Join(",",missing));

        // Use the physical FK catalog to check every existing public FK, including optional and
        // composite keys, rather than assuming that a row count proves referential integrity.
        // PostgreSQL format(%I/%L) quotes catalog identifiers and labels; no review input is SQL.
        var checks = await db.Database.SqlQueryRaw<string>("""
            SELECT format('SELECT %L AS "Value" WHERE EXISTS (SELECT 1 FROM %I.%I x WHERE (%s) AND NOT EXISTS (SELECT 1 FROM %I.%I y WHERE %s))',
                c.conname,ns.nspname,t.relname,
                string_agg(format('x.%I IS NOT NULL',a.attname),
                    CASE WHEN c.confmatchtype='f' THEN ' OR ' ELSE ' AND ' END ORDER BY k.ord),
                pn.nspname,p.relname,string_agg(format('x.%I = y.%I',a.attname,b.attname),' AND ' ORDER BY k.ord)) AS "Value"
            FROM pg_catalog.pg_constraint c
            JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
            JOIN pg_catalog.pg_namespace ns ON ns.oid=t.relnamespace
            JOIN pg_catalog.pg_class p ON p.oid=c.confrelid
            JOIN pg_catalog.pg_namespace pn ON pn.oid=p.relnamespace
            CROSS JOIN LATERAL unnest(c.conkey,c.confkey) WITH ORDINALITY AS k(ca,pa,ord)
            JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attnum=k.ca
            JOIN pg_catalog.pg_attribute b ON b.attrelid=p.oid AND b.attnum=k.pa
            WHERE c.contype='f' AND ns.nspname='public'
            GROUP BY c.oid,c.conname,c.confmatchtype,ns.nspname,t.relname,pn.nspname,p.relname
            """).ToArrayAsync(ct);
        Require(checks.Length > 0, "physical FK inventory unavailable");
        var orphans = await db.Database.SqlQueryRaw<string>(string.Join(" UNION ALL ",checks)).ToArrayAsync(ct);
        Require(orphans.Length == 0, "orphan foreign keys: " + string.Join(",",orphans));
    }

    private sealed record RuntimeClass(int Id, ResolvedFeePlanDto Fee, ResolvedWeights Weight);

    private static async Task<RuntimeClass[]> ReadRuntimeAsync(AppDbContext db, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var services = new ServiceCollection();
        services.AddSingleton(db);
        services.AddSingleton<ICourseClassRepository, CourseClassRepository>();
        services.AddSingleton<IFeePlanRepository, FeePlanRepository>();
        services.AddSingleton<IGradebookWeightPolicyRepository, GradebookWeightPolicyRepository>();
        await using var provider = services.BuildServiceProvider();
        var uow = new UnitOfWork(provider);
        var resolver = new ResolveClassFeePlanQueryHandler(uow);
        var classes = await db.CourseClasses.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(ct);
        var result = new List<RuntimeClass>();
        foreach (var cls in classes)
        {
            var fee = await resolver.Handle(new ResolveClassFeePlanQuery(cls.Id), ct);
            Require(fee.IsSuccess && fee.Data is not null, "fee resolver class " + cls.Id);
            result.Add(new(cls.Id, fee.Data!, await GradebookWeightResolver.ResolveAsync(uow, cls, ct)));
        }
        db.ChangeTracker.Clear();
        return result.ToArray();
    }

    private static async Task<Dictionary<(string Kind, int Id), JsonElement>> ReadDecisionsAsync(AppDbContext db,
        string fingerprint, CancellationToken ct)
    {
        Require(await db.Database.SqlQuery<string>($"""
            SELECT "ReviewFingerprint" AS "Value" FROM public."LegacyCourseCutoverArchive"
            WHERE "ReviewFingerprint" <> {fingerprint}
            """).CountAsync(ct) == 0, "archive fingerprint");
        var data = await db.Database.SqlQueryRaw<string>("""
            SELECT jsonb_build_object('kind',"SourceKind",'id',"SourceId",'payload',"Payload")::text AS "Value"
            FROM public."LegacyCourseCutoverArchive" WHERE "SourceKind" IN ('ProfileDecision','GrammarDecision','FeeCopy','WeightCopy')
            """).ToArrayAsync(ct);
        var result = new Dictionary<(string,int), JsonElement>();
        foreach (var row in data)
        {
            using var doc = JsonDocument.Parse(row);
            var root = doc.RootElement;
            result.Add((root.GetProperty("kind").GetString()!, root.GetProperty("id").GetInt32()), root.GetProperty("payload").Clone());
        }
        return result;
    }

    private static void VerifyRuntime(RuntimeClass[] before, RuntimeClass[] after,
        Dictionary<(string Kind,int Id),JsonElement> decisions)
    {
        Require(before.Select(x => x.Id).SequenceEqual(after.Select(x => x.Id)), "runtime class identities");
        foreach (var (old, current) in before.Zip(after))
        {
            var expectedFeeId = old.Fee.FeePlanId;
            var expectedFeeSource = old.Fee.Source;
            if (decisions.TryGetValue(("FeeCopy",old.Id), out var feeCopy))
            {
                Require(feeCopy.GetProperty("SourceId").GetInt32() == expectedFeeId, "fee copy original ID " + old.Id);
                expectedFeeId = feeCopy.GetProperty("CopyId").GetInt32();
                expectedFeeSource = "Class";
            }
            Require(current.Fee.Exists == old.Fee.Exists && current.Fee.Amount == old.Fee.Amount &&
                current.Fee.Title == old.Fee.Title && current.Fee.Currency == old.Fee.Currency &&
                current.Fee.FeePlanId == expectedFeeId && current.Fee.Source == expectedFeeSource,
                "effective fee changed for class " + old.Id);
            var expectedWeightSource = decisions.ContainsKey(("WeightCopy",old.Id)) ? "Class" : old.Weight.Source;
            Require(current.Weight.AttendancePercent == old.Weight.AttendancePercent &&
                current.Weight.HomeworkPercent == old.Weight.HomeworkPercent &&
                current.Weight.QuizzesPercent == old.Weight.QuizzesPercent && current.Weight.Source == expectedWeightSource,
                "effective grade weights changed for class " + old.Id);
        }
    }

    // The caller owns the isolated rollback transaction and has acquired maintenance locks.
    public static async Task<ReconciledCutover> RunAsync(AppDbContext db, CutoverReview review, CancellationToken ct, ReviewedCutoverTarget? approvedTarget = null)
    {
        if (review.Profiles is null || review.Grammar is null || review.ArchivedAudienceIds is null)
            throw new InvalidOperationException("Explicit review arrays required.");
        await ReviewedCutover.LockReconciliationAsync(db, ct, approvedTarget);
        var manifest = await LegacyCutover.ReadAsync(db, ct);
        Require(string.Equals(LegacyCutover.Fingerprint(manifest), review.SourceFingerprint, StringComparison.Ordinal),
            "review is stale");
        await VerifyRelationshipsAsync(db, ct);
        var before = await ReadProtectedAsync(db, ct);
        var totals = await ReadFinancialTotalsAsync(db, ct);
        var mutable = await ReadMutableAsync(db, review, ct);
        var sources = await ReadArchiveSourcesAsync(db, false, ct);
        var runtime = await ReadRuntimeAsync(db, ct);
        var publicBefore = await CutoverReadiness.CaptureAsync(db, ct);
        var stage = await ReviewedCutover.StageAsync(db, review, ct, approvedTarget);
        db.ChangeTracker.Clear();
        var protectedAfterStaging = await ReadProtectedAsync(db, ct);
        Require(Enumerable.SequenceEqual(before, protectedAfterStaging), "protected table changed during staging");
        var mutableAfterStaging = await ReadMutableAsync(db, review, ct);
        Require(Enumerable.SequenceEqual(mutable, mutableAfterStaging), "original row changed during staging");
        Require(sources == await ReadArchiveSourcesAsync(db, true, ct), "archive source coverage/payload");

        var decisions = await ReadDecisionsAsync(db, stage.ReviewFingerprint, ct);
        Require(stage.ArchivedRows == sources.Rows + decisions.Count &&
            decisions.Count == review.Profiles.Length + review.Grammar.Length + stage.FeeCopies + stage.WeightCopies,
            "archive decisions/copies coverage");
        Require(await db.Database.SqlQueryRaw<int>("""
            SELECT count(*)::integer AS "Value" FROM public."LegacyCourseCutoverArchive"
            """).SingleAsync(ct) == stage.ArchivedRows, "archive total count");
        foreach (var decision in review.Profiles)
        {
            Require(decisions.TryGetValue(("ProfileDecision",decision.ProfileId), out var payload) &&
                payload.GetProperty("ProgramId").GetInt32() == decision.ProgramId &&
                payload.GetProperty("CopyAsDraft").GetBoolean() == decision.CopyAsDraft, "profile decision provenance");
            if (!decision.CopyAsDraft) continue;
            var source = await db.CoursePublicProfiles.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == decision.ProfileId, ct);
            var target = await db.AcademicPrograms.AsNoTracking().SingleAsync(x => x.Id == decision.ProgramId, ct);
            Require(!target.PublicIsPublished && target.PublicLanguage == source.Language &&
                target.PublicShortDescription == source.ShortDescription && target.PublicDescription == source.Description &&
                target.PublicHighlights == source.Highlights && target.PublicAudience == source.Audience &&
                target.PublicImageUrl == source.ImageUrl && target.PublicSortOrder == source.SortOrder,
                "profile draft parity");
        }
        foreach (var decision in review.Grammar)
        {
            Require(decisions.TryGetValue(("GrammarDecision",decision.LessonId), out var payload) &&
                (payload.GetProperty("ProgramId").ValueKind == JsonValueKind.Null ? (int?)null : payload.GetProperty("ProgramId").GetInt32())
                    == decision.ProgramId, "grammar decision provenance");
            var lesson = await db.GrammarLessons.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == decision.LessonId, ct);
            var original = manifest.Grammar.Single(x => x.Id == lesson.Id);
            Require(lesson.RelatedCourseId == original.CourseId &&
                lesson.RelatedProgramId == (decision.ProgramId ?? original.RelatedProgramId), "grammar link parity");
        }
        var feeCopies = manifest.Fees.Classes.Where(x => x.Action == "CopyLegacyToClassOverride").ToArray();
        var weightCopies = manifest.Weights.Where(x => x.Action == "CopyCourse").ToArray();
        Require(stage.FeeCopies == feeCopies.Length && stage.WeightCopies == weightCopies.Length, "copy counts");
        foreach (var expected in feeCopies)
        {
            Require(decisions.TryGetValue(("FeeCopy",expected.ClassId), out var payload) &&
                payload.GetProperty("SourceId").GetInt32() == expected.LegacyFeeId, "fee provenance");
            var copyId = payload.GetProperty("CopyId").GetInt32();
            var copy = await db.FeePlans.AsNoTracking().SingleAsync(x => x.Id == copyId, ct);
            Require(copy.ClassId == expected.ClassId && copy.CourseId is null && copy.ProgramId is null &&
                copy.TermId == expected.TermId && copy.Amount == expected.Amount && copy.Title == expected.FeeTitle &&
                copy.Currency == expected.Currency, "exact fee copy");
        }
        foreach (var expected in weightCopies)
        {
            Require(decisions.TryGetValue(("WeightCopy",expected.ClassId), out var payload) &&
                payload.GetProperty("SourceId").GetInt32() == expected.SourcePolicyId, "weight provenance");
            var copyId = payload.GetProperty("CopyId").GetInt32();
            var copy = await db.GradebookWeightPolicies.AsNoTracking().SingleAsync(x => x.Id == copyId, ct);
            Require(copy.ClassId == expected.ClassId && copy.CourseId is null &&
                copy.AttendancePercent == expected.Attendance && copy.HomeworkPercent == expected.Homework &&
                copy.QuizzesPercent == expected.Quizzes, "exact weight copy");
        }
        VerifyRuntime(runtime, await ReadRuntimeAsync(db, ct), decisions);
        await VerifyRelationshipsAsync(db, ct);
        var totalsAfterStaging = await ReadFinancialTotalsAsync(db, ct);
        Require(Enumerable.SequenceEqual(totals, totalsAfterStaging), "financial totals changed during staging");
        var stagedFull = await ReadStagedFullAsync(db, ct);
        // Detachment is simulated only, after proving original source/archival parity.
        // No other class field or consumer is altered, and the caller always rolls back.
        var expectedDetached = manifest.Classes.Count(x => !x.Deleted && x.CourseId.HasValue);
        var detached = await db.CourseClasses.Where(x => x.CourseId != null)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.CourseId, (int?)null), ct);
        Require(detached == expectedDetached, "detachment count");
        Require(!await db.CourseClasses.IgnoreQueryFilters().AnyAsync(x => x.CourseId != null, ct),
            "legacy class link remains");
        var protectedAfterDetachment = await ReadProtectedAsync(db, ct);
        Require(Enumerable.SequenceEqual(before, protectedAfterDetachment), "protected table changed on detachment");
        var mutableAfterDetachment = await ReadMutableAsync(db, review, ct);
        Require(Enumerable.SequenceEqual(mutable.Where(x => x.Table != "ClassFull"),
            mutableAfterDetachment.Where(x => x.Table != "ClassFull")), "class identity/core or original row changed");
        VerifyRuntime(runtime, await ReadRuntimeAsync(db, ct), decisions);
        await VerifyRelationshipsAsync(db, ct);
        var totalsAfterDetachment = await ReadFinancialTotalsAsync(db, ct);
        Require(Enumerable.SequenceEqual(totals, totalsAfterDetachment), "financial totals changed on detachment");
        var fullAfterDetachment = await ReadStagedFullAsync(db, ct);
        Require(Enumerable.SequenceEqual(stagedFull, fullAfterDetachment), "staged content or archive changed on detachment");
        var publicAfter = await CutoverReadiness.CaptureAsync(db, ct);
        var readiness = CutoverReadiness.Compare(publicBefore, publicAfter);
        return new(stage, new(before, totals, mutable.Single(x => x.Table == "ProgramCore").Rows,
            mutable.Single(x => x.Table == "ClassFull").Rows, runtime.Length, detached, checked((int)sources.Rows),
            feeCopies.Length + weightCopies.Length, true, true, true, true), readiness);
    }
}
