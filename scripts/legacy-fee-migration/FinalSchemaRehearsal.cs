using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using LanguageInstitute.Domain.Entities;
using System.Text.Json;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Application.Features.Catalog;
using LanguageInstitute.Application.Features.Classes;
using LanguageInstitute.Application.Features.Classroom;
using LanguageInstitute.Application.Features.Grammar;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Application.Features.PublicSite;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Repository;
using Microsoft.Extensions.DependencyInjection;

namespace Tobe.LegacyFees;

public sealed record FinalSchemaEvidence(int ArchivedFeeRows, int ArchivedWeightRows, int HistoricalInvoiceReferences,
    int RemovedCourseRows, int RemovedProfileRows, int PreservedTables, bool ForeignKeysPreserved,
    bool HistoricalRowsImmutable, bool SourceAndFinancialParity, string[] RuntimeModelBlockers,
    string[] FinalModelBlockers, string[] FinalSnapshotDifferences, bool FinalModelReadParity, bool FinalPublicReadParity, bool FinalApplicationReadParity)
{
    public bool RuntimeModelCompatible => RuntimeModelBlockers.Length == 0;
    public bool FinalModelCompatible => FinalModelBlockers.Length == 0 && FinalSnapshotDifferences.Length == 0 && FinalModelReadParity && FinalPublicReadParity && FinalApplicationReadParity;
}
public sealed record FinalSchemaResult(ReconciledCutover Reconciliation, FinalSchemaEvidence Schema)
{
    // This candidate schema is intentionally not compatible with the current EF model.
    public bool PhysicalRemovalAuthorized => false;
}

public static class FinalSchemaRehearsal
{
    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException("PC06C final schema failed: " + detail);
    }

    private static Task<int> CountAsync(AppDbContext db, string sql, CancellationToken ct) =>
        db.Database.SqlQueryRaw<int>(sql).SingleAsync(ct);

    // Normalize only the explicitly retired relationship columns. Historical rows keep
    // their IDs, amounts, audit fields, terms and every other field byte-for-byte in JSON.
    private static Task<TableEvidence[]> EvidenceAsync(AppDbContext db, bool final, CancellationToken ct)
    {
        var queries = CutoverReconciliation.ProtectedTables
            .Where(t => t is not ("Courses" or "CoursePublicProfiles"))
            .Concat(["Programs", "LegacyCourseCutoverArchive"])
            .Select(t => (t, $"SELECT to_jsonb(t) AS payload FROM public.\"{t}\" t")).ToList();
        queries.Add(("CourseClasses", final
            ? """SELECT to_jsonb(t) AS payload FROM public."CourseClasses" t"""
            : """SELECT to_jsonb(t)-'CourseId' AS payload FROM public."CourseClasses" t"""));
        queries.Add(("GrammarLessons", final
            ? """SELECT to_jsonb(t) AS payload FROM public."GrammarLessons" t"""
            : """SELECT to_jsonb(t)-'RelatedCourseId' AS payload FROM public."GrammarLessons" t"""));
        foreach (var table in new[] { "FeePlans", "GradebookWeightPolicies" })
            queries.Add((table, final
                ? $"SELECT to_jsonb(t)-'ArchivedCourseId' || jsonb_build_object('CourseId',t.\"ArchivedCourseId\") AS payload FROM public.\"{table}\" t"
                : $"SELECT to_jsonb(t) AS payload FROM public.\"{table}\" t"));
        return CutoverReconciliation.EvidenceAsync(db, queries, ct);
    }

    private static async Task<string[]> ForeignKeysAsync(AppDbContext db, CancellationToken ct) =>
        (await db.Database.SqlQueryRaw<string>("""
            SELECT concat(ns.nspname,'.',t.relname,':',c.conname,':',pg_get_constraintdef(c.oid),':',c.convalidated) AS "Value"
            FROM pg_catalog.pg_constraint c
            JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
            JOIN pg_catalog.pg_namespace ns ON ns.oid=t.relnamespace
            WHERE c.contype='f' AND ns.nspname='public'
            """).ToArrayAsync(ct)).Order(StringComparer.Ordinal).ToArray();

    // Compare the actual registered runtime EF model with the physical candidate,
    // not a hand-maintained claim that DDL success implies runtime compatibility.
    internal static async Task<string[]> RuntimeModelBlockersAsync(AppDbContext db, CancellationToken ct)
    {
        var columns = await db.Database.SqlQueryRaw<string>("""
            SELECT concat(table_name,':',column_name,':',is_nullable) AS "Value"
            FROM information_schema.columns WHERE table_schema='public'
            """).ToArrayAsync(ct);
        var actualColumns = columns.ToDictionary(x =>
        {
            var parts = x.Split(':'); return (parts[0],parts[1]);
        }, x => x.EndsWith(":YES", StringComparison.Ordinal));
        var physicalFks = await db.Database.SqlQueryRaw<string>("""
            SELECT concat(t.relname,':',c.conname) AS "Value"
            FROM pg_catalog.pg_constraint c
            JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
            JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
            WHERE n.nspname='public' AND c.contype='f' AND c.convalidated
            """).ToArrayAsync(ct);
        var actualFks = physicalFks.ToHashSet(StringComparer.Ordinal);
        var issues = new HashSet<string>(StringComparer.Ordinal);
        var model = db.Model.GetRelationalModel();
        foreach (var table in model.Tables.Where(t => t.Schema is null or "public"))
        {
            if (!actualColumns.Keys.Any(k => k.Item1 == table.Name))
            {
                issues.Add("MissingTable:" + table.Name);
                continue;
            }
            foreach (var column in table.Columns)
            {
                var key = (table.Name,column.Name);
                if (!actualColumns.TryGetValue(key, out var nullable))
                    issues.Add("MissingColumn:" + table.Name + "." + column.Name);
                else if (nullable != column.IsNullable)
                    issues.Add("NullabilityMismatch:" + table.Name + "." + column.Name);
            }
            foreach (var fk in table.ForeignKeyConstraints)
                if (!actualFks.Contains(table.Name + ":" + fk.Name))
                    issues.Add("MissingForeignKey:" + table.Name + "." + fk.Name);
        }
        // A final runtime must also map the archival scope and invoice FK. Merely
        // ignoring every missing column is not sufficient to satisfy the contract.
        foreach (var name in new[] { "FeePlans", "GradebookWeightPolicies" })
            if (!model.Tables.Any(t => t.Name == name && t.Columns.Any(c => c.Name == "ArchivedCourseId")))
                issues.Add("MissingModelColumn:" + name + ".ArchivedCourseId");
        if (!model.Tables.Any(t => t.Name == "InvoiceLineItems" &&
            t.ForeignKeyConstraints.Any(f => f.Name == "FK_InvoiceLineItems_FeePlans_FeePlanId")))
            issues.Add("MissingModelForeignKey:InvoiceLineItems.FK_InvoiceLineItems_FeePlans_FeePlanId");
        return issues.Order(StringComparer.Ordinal).ToArray();
    }

    // The final model uses the existing PostgreSQL connection/transaction so it
    // sees the transactional DDL and all staged rows, never another database.
    private static async Task<(string[] Blockers, string[] SnapshotDifferences, bool ReadParity, bool PublicReadParity, bool ApplicationReadParity)> VerifyFinalModelAsync(
        AppDbContext db, int historicalFees, int historicalWeights, int invoiceReferences, CutoverReadiness.Snapshot expectedPublic, CancellationToken ct)
    {
        var connection = (Npgsql.NpgsqlConnection)db.Database.GetDbConnection();
        await using var final = new FinalProgramDbContext(new DbContextOptionsBuilder<FinalProgramDbContext>()
            .UseNpgsql(connection).Options);
        await final.Database.UseTransactionAsync(db.Database.CurrentTransaction!.GetDbTransaction(), ct);
        var blockers = await RuntimeModelBlockersAsync(final, ct);
        if (blockers.Length != 0)
            return (blockers, [], false, false, false);

        var snapshot = final.GetService<IMigrationsAssembly>().ModelSnapshot
            ?? throw new InvalidOperationException("PC06E final model snapshot missing.");
        var snapshotModel = final.GetService<IModelRuntimeInitializer>()
            .Initialize(snapshot.Model, designTime: true);
        var designModel = final.GetService<IDesignTimeModel>().Model;
        var differences = final.GetService<IMigrationsModelDiffer>()
            .GetDifferences(snapshotModel.GetRelationalModel(), designModel.GetRelationalModel())
            .Select(op => op.GetType().Name).ToArray();

        // Materialize the final entities, not just SQL COUNT projections. Include
        // Program/Term relationships and related grammar with the old tables absent.
        var classes = await final.CourseClasses.IgnoreQueryFilters().AsNoTracking()
            .Include(c => c.Program).Include(c => c.Term).ToListAsync(ct);
        var fees = await final.FeePlans.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var weights = await final.GradebookWeightPolicies.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var grammar = await final.GrammarLessons.IgnoreQueryFilters().AsNoTracking()
            .Include(g => g.RelatedProgram).ToListAsync(ct);
        var feeIds = fees.Where(f => f.ArchivedCourseId.HasValue).Select(f => f.Id).ToHashSet();
        var historicalReferences = await final.InvoiceLineItems.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.FeePlanId.HasValue && feeIds.Contains(l.FeePlanId.Value)).CountAsync(ct);
        var parity = classes.All(c => c.ProgramId.HasValue && c.PlannedSessionCount > 0 &&
            c.SessionDurationMinutes is >= 15 and <= 240 && c.CourseId is null) &&
            classes.Count == await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."CourseClasses" """, ct) &&
            fees.Count == await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."FeePlans" """, ct) &&
            weights.Count == await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."GradebookWeightPolicies" """, ct) &&
            grammar.Count == await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."GrammarLessons" """, ct) &&
            fees.Count(f => f.ArchivedCourseId.HasValue) == historicalFees &&
            weights.Count(g => g.ArchivedCourseId.HasValue) == historicalWeights &&
            historicalReferences == invoiceReferences;
        // Invoke existing REST/MCP handlers over the final context. The legacy list
        // is the intentionally empty compatibility contract; Program and placement
        // data must match the staged post-detachment catalog exactly.
        var finalPublic = await CutoverReadiness.CaptureAsync(final, ct);
        var publicParity = finalPublic.Courses.Length == 0 &&
            finalPublic.RestMcpMismatchClasses.Length == 0 && finalPublic.RestMcpMismatchPrograms.Length == 0 &&
            JsonSerializer.Serialize(finalPublic.Programs) == JsonSerializer.Serialize(expectedPublic.Programs) &&
            JsonSerializer.Serialize(finalPublic.Placement) == JsonSerializer.Serialize(expectedPublic.Placement);
        var applicationParity = await VerifyFinalApplicationReadsAsync(final, ct);
        return (blockers, differences, parity, publicParity, applicationParity);
    }

    // Real application handlers over the final context, including the read-only
    // history response; no fake IQueryable or legacy database is substituted.
    private static async Task<bool> VerifyFinalApplicationReadsAsync(FinalProgramDbContext db, CancellationToken ct)
    {
        var services = new ServiceCollection();
        services.AddSingleton<AppDbContext>(db);
        services.AddSingleton<ICourseClassRepository, CourseClassRepository>();
        services.AddSingleton<IAcademicProgramRepository, AcademicProgramRepository>();
        services.AddSingleton<IAcademicTermRepository, AcademicTermRepository>();
        services.AddSingleton<IClassEnrollmentRepository, ClassEnrollmentRepository>();
        services.AddSingleton<IWaitlistEntryRepository, WaitlistEntryRepository>();
        services.AddSingleton<IClassSessionOccurrenceRepository, ClassSessionOccurrenceRepository>();
        services.AddSingleton<IFeePlanRepository, FeePlanRepository>();
        services.AddSingleton<IGradebookWeightPolicyRepository, GradebookWeightPolicyRepository>();
        services.AddSingleton<IGrammarLessonRepository, GrammarLessonRepository>();
        services.AddSingleton<IContentLanguageRepository, ContentLanguageRepository>();
        services.AddSingleton<ITeacherProfileRepository, TeacherProfileRepository>();
        services.AddSingleton<IReviewRepository, ReviewRepository>();
        services.AddSingleton<IClassScheduleRepository, ClassScheduleRepository>();
        await using var provider = services.BuildServiceProvider();
        var uow = new UnitOfWork(provider);
        var catalog = await new GetProgramsQueryHandler(uow).Handle(new(), ct);
        var retired = await new GetCoursesQueryHandler(uow).Handle(new(null), ct);
        var classes = await new GetClassesQueryHandler(uow).Handle(new(), ct);
        var fees = await new GetFeePlansQueryHandler(uow).Handle(new(null, null, null), ct);
        var schedule = await new GetPublicScheduleQueryHandler(uow).Handle(new(null), ct);
        if (!catalog.IsSuccess || catalog.Data is null || !retired.IsSuccess || retired.Data is null ||
            !classes.IsSuccess || classes.Data is null || !fees.IsSuccess || fees.Data is null ||
            !schedule.IsSuccess || schedule.Data is null || retired.Data.Count != 0 ||
            catalog.Data.Count != await db.AcademicPrograms.CountAsync(ct) ||
            classes.Data.Count != await db.CourseClasses.CountAsync(ct) ||
            fees.Data.Count != await db.FeePlans.CountAsync(ct) ||
            classes.Data.Any(c => c.CourseId.HasValue || !c.ProgramId.HasValue) ||
            fees.Data.Any(f => f.Scope == "ArchivedCourse" && (f.ArchivedCourseId is not > 0 || f.CourseId.HasValue)) ||
            fees.Data.Count(f => f.Scope == "ArchivedCourse") != await db.FeePlans.CountAsync(f => f.ArchivedCourseId.HasValue, ct))
            return false;

        foreach (var id in classes.Data.Select(c => c.Id).Take(5))
        {
            var detail = await new GetClassByIdQueryHandler(uow).Handle(new(id), ct);
            var fee = await new ResolveClassFeePlanQueryHandler(uow).Handle(new(id), ct);
            var entity = await db.CourseClasses.FirstAsync(c => c.Id == id, ct);
            var grade = await GradebookWeightResolver.ResolveAsync(uow, entity, ct);
            if (!detail.IsSuccess || detail.Data?.ProgramId != entity.ProgramId ||
                !fee.IsSuccess || fee.Data is null || fee.Data.Source is "Course" or "CourseTerm" ||
                grade.Source == GradebookWeightResolver.SourceCourse)
                return false;
        }
        var slugs = await db.GrammarLessons.AsNoTracking().Where(g => g.IsPublished)
            .OrderByDescending(g => g.RelatedProgramId != null).ThenBy(g => g.Id)
            .Select(g => g.Slug).Take(3).ToArrayAsync(ct);
        foreach (var slug in slugs)
        {
            var lesson = await new GetGrammarLessonBySlugQueryHandler(uow).Handle(new(slug), ct);
            if (!lesson.IsSuccess || lesson.Data is null || lesson.Data.RelatedCourseId.HasValue) return false;
        }
        var teachers = await db.TeacherProfiles.AsNoTracking().Where(t => t.IsPublished && t.User.IsActive)
            .OrderBy(t => t.Id).Select(t => t.Id).Take(3).ToArrayAsync(ct);
        foreach (var id in teachers)
        {
            var teacher = await new GetPublicTeacherQueryHandler(uow).Handle(new(id), ct);
            if (!teacher.IsSuccess || teacher.Data is null) return false;
        }
        return true;
    }

    // Reviewed SQL, never an EF startup migration. RESTRICT is deliberate:
    // an unexpected dependent object must abort instead of being cascaded away.
    internal const string CandidateDdl = """
        ALTER TABLE public."CourseClasses" DROP COLUMN "CourseId" RESTRICT;
        ALTER TABLE public."GrammarLessons" DROP COLUMN "RelatedCourseId" RESTRICT;
        ALTER TABLE public."FeePlans" DROP CONSTRAINT "FK_FeePlans_Courses_CourseId";
        ALTER TABLE public."FeePlans" RENAME COLUMN "CourseId" TO "ArchivedCourseId";
        ALTER INDEX public."IX_FeePlans_CourseId_TermId" RENAME TO "IX_FeePlans_ArchivedCourseId_TermId";
        ALTER TABLE public."FeePlans" DROP CONSTRAINT "CK_FeePlans_ProgramScope";
        ALTER TABLE public."FeePlans" ADD CONSTRAINT "CK_FeePlans_FinalScope" CHECK (
            num_nonnulls("ProgramId","ClassId","ArchivedCourseId")=1
            AND coalesce("ProgramId",1)>0 AND coalesce("ClassId",1)>0 AND coalesce("ArchivedCourseId",1)>0);
        ALTER TABLE public."GradebookWeightPolicies" DROP CONSTRAINT "FK_GradebookWeightPolicies_Courses_CourseId";
        ALTER TABLE public."GradebookWeightPolicies" RENAME COLUMN "CourseId" TO "ArchivedCourseId";
        ALTER INDEX public."IX_GradebookWeightPolicies_CourseId" RENAME TO "IX_GradebookWeightPolicies_ArchivedCourseId";
        ALTER TABLE public."GradebookWeightPolicies" ADD CONSTRAINT "CK_GradebookWeightPolicies_FinalScope" CHECK (
            num_nonnulls("ClassId","ArchivedCourseId")=1 AND coalesce("ClassId",1)>0 AND coalesce("ArchivedCourseId",1)>0);
        ALTER TABLE public."CourseClasses" ALTER COLUMN "ProgramId" SET NOT NULL;
        ALTER TABLE public."CourseClasses" ALTER COLUMN "PlannedSessionCount" SET NOT NULL;
        ALTER TABLE public."CourseClasses" ALTER COLUMN "SessionDurationMinutes" SET NOT NULL;
        ALTER TABLE public."CourseClasses" ADD CONSTRAINT "CK_CourseClasses_FinalPlan"
            CHECK ("PlannedSessionCount">0 AND "SessionDurationMinutes" BETWEEN 15 AND 240);
        DROP TABLE public."CoursePublicProfiles" RESTRICT;
        DROP TABLE public."Courses" RESTRICT;
        ALTER TABLE public."InvoiceLineItems" ADD CONSTRAINT "FK_InvoiceLineItems_FeePlans_FeePlanId"
            FOREIGN KEY ("FeePlanId") REFERENCES public."FeePlans" ("Id") ON DELETE RESTRICT;
        CREATE INDEX "IX_InvoiceLineItems_FeePlanId" ON public."InvoiceLineItems" ("FeePlanId");
        CREATE FUNCTION public.prevent_archived_course_mutation() RETURNS trigger LANGUAGE plpgsql
        SET search_path = pg_catalog, public AS $guard$
        BEGIN
            IF TG_OP = 'INSERT' THEN
                IF NEW."ArchivedCourseId" IS NOT NULL THEN
                    RAISE EXCEPTION 'Historical course scope is immutable' USING ERRCODE='23514';
                END IF;
                RETURN NEW;
            END IF;
            IF OLD."ArchivedCourseId" IS NOT NULL THEN
                RAISE EXCEPTION 'Historical course scope is immutable' USING ERRCODE='23514';
            END IF;
            IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
            IF NEW."ArchivedCourseId" IS NOT NULL THEN
                RAISE EXCEPTION 'Historical course scope is immutable' USING ERRCODE='23514';
            END IF;
            RETURN NEW;
        END;
        $guard$;
        CREATE TRIGGER "TR_FeePlans_ArchivedCourseImmutable" BEFORE INSERT OR UPDATE OR DELETE ON public."FeePlans"
            FOR EACH ROW EXECUTE FUNCTION public.prevent_archived_course_mutation();
        CREATE TRIGGER "TR_GradebookWeights_ArchivedCourseImmutable" BEFORE INSERT OR UPDATE OR DELETE ON public."GradebookWeightPolicies"
            FOR EACH ROW EXECUTE FUNCTION public.prevent_archived_course_mutation();
        CREATE FUNCTION public.prevent_cutover_archive_mutation() RETURNS trigger LANGUAGE plpgsql
        SET search_path = pg_catalog, public AS $guard$
        BEGIN
            RAISE EXCEPTION 'Final course archive is immutable' USING ERRCODE='23514';
        END;
        $guard$;
        CREATE TRIGGER "TR_LegacyCourseArchive_Immutable" BEFORE INSERT OR UPDATE OR DELETE ON public."LegacyCourseCutoverArchive"
            FOR EACH ROW EXECUTE FUNCTION public.prevent_cutover_archive_mutation();
        CREATE TRIGGER "TR_LegacyCourseArchive_NoTruncate" BEFORE TRUNCATE ON public."LegacyCourseCutoverArchive"
            FOR EACH STATEMENT EXECUTE FUNCTION public.prevent_cutover_archive_mutation();
        CREATE TRIGGER "TR_FeePlans_NoTruncate" BEFORE TRUNCATE ON public."FeePlans"
            FOR EACH STATEMENT EXECUTE FUNCTION public.prevent_cutover_archive_mutation();
        CREATE TRIGGER "TR_GradebookWeights_NoTruncate" BEFORE TRUNCATE ON public."GradebookWeightPolicies"
            FOR EACH STATEMENT EXECUTE FUNCTION public.prevent_cutover_archive_mutation();
        """;

    // Called by rollback-only rehearsal or the explicitly reviewed disposable-restore
    // apply wrapper. All destructive DDL remains within the caller's transaction.
    public static async Task<FinalSchemaResult> RunAsync(AppDbContext db, CutoverReview review, CancellationToken ct, ReviewedCutoverTarget? target = null)
    {
        await ReviewedCutover.LockReconciliationAsync(db, ct, target);
        var reconciliation = await CutoverReconciliation.RunAsync(db, review, ct, target);
        // Public/route blockers are returned unchanged; this SQL-only rehearsal cannot resolve them.
        var archiveCount = await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."LegacyCourseCutoverArchive" """, ct);
        Require(archiveCount == reconciliation.Staging.ArchivedRows, "reviewed archive count");
        var fees = await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."FeePlans" WHERE "CourseId" IS NOT NULL""", ct);
        var weights = await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."GradebookWeightPolicies" WHERE "CourseId" IS NOT NULL""", ct);
        var courses = await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."Courses" """, ct);
        var profiles = await CountAsync(db, """SELECT count(*)::int AS "Value" FROM public."CoursePublicProfiles" """, ct);
        var references = await CountAsync(db, """
            SELECT count(*)::int AS "Value" FROM public."InvoiceLineItems" l JOIN public."FeePlans" f ON f."Id"=l."FeePlanId"
            WHERE f."CourseId" IS NOT NULL
            """, ct);
        Require(await CountAsync(db, """
            SELECT count(*)::int AS "Value" FROM public."GrammarLessons"
            WHERE "RelatedCourseId" IS NOT NULL AND NOT "IsDeleted" AND "RelatedProgramId" IS NULL
            """, ct) == 0, "unmapped live grammar link");
        // Verify archived dropped tables and retained historical rows still match originals.
        var sourceMismatch = await CountAsync(db, """
            SELECT count(*)::int AS "Value" FROM (
                SELECT 'Course' AS kind,"Id" AS id,to_jsonb(t) AS payload FROM public."Courses" t
                UNION ALL SELECT 'PublicProfile',"Id",to_jsonb(t) FROM public."CoursePublicProfiles" t
                UNION ALL SELECT 'FeePlan',"Id",to_jsonb(t) FROM public."FeePlans" t WHERE "CourseId" IS NOT NULL
                UNION ALL SELECT 'WeightPolicy',"Id",to_jsonb(t) FROM public."GradebookWeightPolicies" t WHERE "CourseId" IS NOT NULL
            ) s FULL JOIN (SELECT * FROM public."LegacyCourseCutoverArchive"
                WHERE "SourceKind" IN ('Course','PublicProfile','FeePlan','WeightPolicy')) a
            ON a."SourceKind"=s.kind AND a."SourceId"=s.id
            WHERE s.payload IS DISTINCT FROM a."Payload"
            """, ct);
        Require(sourceMismatch == 0, "missing or altered archive source");
        var expectedPublic = await CutoverReadiness.CaptureAsync(db, ct);
        var before = await EvidenceAsync(db, false, ct);
        var fks = await ForeignKeysAsync(db, ct);
        // Match exact expected retired FK names, not a substring that could hide drift.
        var retired = new HashSet<string>(StringComparer.Ordinal)
        {
            "FK_CourseClasses_Courses_CourseId", "FK_GrammarLessons_Courses_RelatedCourseId",
            "FK_FeePlans_Courses_CourseId", "FK_GradebookWeightPolicies_Courses_CourseId",
            "FK_CoursePublicProfiles_Courses_CourseId", "FK_Courses_Programs_ProgramId"
        };
        var expectedFks = fks.Where(x => !retired.Contains(x.Split(':')[1])).ToArray();
        Require(fks.Length - expectedFks.Length == retired.Count, "retired FK inventory differs");
        db.ChangeTracker.Clear();
        await db.Database.ExecuteSqlRawAsync(CandidateDdl, ct);
        var after = await EvidenceAsync(db, true, ct);
        Require(Enumerable.SequenceEqual(before, after), "retained row digest changed");
        var actualFks = await ForeignKeysAsync(db, ct);
        const string invoiceFk = "public.InvoiceLineItems:FK_InvoiceLineItems_FeePlans_FeePlanId:";
        Require(actualFks.Count(x => x.StartsWith(invoiceFk, StringComparison.Ordinal)) == 1 &&
            Enumerable.SequenceEqual(expectedFks, actualFks.Where(x => !x.StartsWith(invoiceFk, StringComparison.Ordinal))),
            "unexpected foreign key change");
        Require(await CountAsync(db, """
            SELECT count(*)::int AS "Value" FROM pg_catalog.pg_constraint
            WHERE conname='FK_InvoiceLineItems_FeePlans_FeePlanId' AND conrelid='public."InvoiceLineItems"'::regclass
                AND confrelid='public."FeePlans"'::regclass AND confdeltype='r' AND convalidated
            """, ct) == 1, "historical fee FK not enforced");
        Require(await CountAsync(db, """
            SELECT count(*)::int AS "Value" FROM public."InvoiceLineItems" l
            WHERE l."FeePlanId" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM public."FeePlans" f WHERE f."Id"=l."FeePlanId")
            """, ct) == 0, "historical invoice fee reference lost");
        Require(await CountAsync(db, """
            SELECT count(*)::int AS "Value" FROM public."InvoiceLineItems" l JOIN public."FeePlans" f ON f."Id"=l."FeePlanId"
            WHERE f."ArchivedCourseId" IS NOT NULL
            """, ct) == references, "historical invoice reference count changed");
        Require(await CountAsync(db, """
            SELECT count(*)::int AS "Value" FROM information_schema.columns WHERE table_schema='public'
            AND ((table_name IN ('CourseClasses','FeePlans','GradebookWeightPolicies') AND column_name='CourseId')
                OR (table_name='GrammarLessons' AND column_name='RelatedCourseId')
                OR table_name IN ('Courses','CoursePublicProfiles'))
            """, ct) == 0, "operational legacy schema remains");
        await CheckImmutableAsync(db, fees, weights, archiveCount, references, ct);
        var runtimeBlockers = await RuntimeModelBlockersAsync(db, ct);
        var finalModel = await VerifyFinalModelAsync(db, fees, weights, references, expectedPublic, ct);
        Require(finalModel.Blockers.Length == 0, "final EF mappings: " + string.Join(", ", finalModel.Blockers));
        Require(finalModel.SnapshotDifferences.Length == 0, "final EF snapshot drift: " + string.Join(", ", finalModel.SnapshotDifferences));
        Require(finalModel.ReadParity, "final EF materialization changed historical references");
        Require(finalModel.PublicReadParity, "final REST/MCP/placement handler parity failed");
        Require(finalModel.ApplicationReadParity, "final application reads or immutable fee DTO parity failed");
        return new(reconciliation, new(fees, weights, references, courses, profiles, before.Length, true, true, true,
            runtimeBlockers, finalModel.Blockers, finalModel.SnapshotDifferences, finalModel.ReadParity, finalModel.PublicReadParity, finalModel.ApplicationReadParity));
    }

    private static async Task CheckImmutableAsync(AppDbContext db, int fees, int weights, int archiveRows, int references, CancellationToken ct)
    {
        var tx = db.Database.CurrentTransaction!;
        async Task RejectAsync(string sql, string state = "23514", string? message = "Historical course scope is immutable")
        {
            await tx.CreateSavepointAsync("pc06c_immutable_guard", ct);
            try
            {
                await db.Database.ExecuteSqlRawAsync(sql, ct);
                throw new InvalidOperationException("PC06C historical mutation accepted.");
            }
            catch (Npgsql.PostgresException ex) when (ex.SqlState == state &&
                (message is null || ex.MessageText == message)) { }
            finally { await tx.RollbackToSavepointAsync("pc06c_immutable_guard", CancellationToken.None); }
        }
        if (fees > 0)
        {
            await RejectAsync("""UPDATE public."FeePlans" SET "Amount"="Amount" WHERE "ArchivedCourseId" IS NOT NULL""");
            await RejectAsync("""DELETE FROM public."FeePlans" WHERE "ArchivedCourseId" IS NOT NULL""");
        }
        if (weights > 0)
        {
            await RejectAsync("""UPDATE public."GradebookWeightPolicies" SET "AttendancePercent"="AttendancePercent" WHERE "ArchivedCourseId" IS NOT NULL""");
            await RejectAsync("""DELETE FROM public."GradebookWeightPolicies" WHERE "ArchivedCourseId" IS NOT NULL""");
        }
        if (archiveRows > 0)
            await RejectAsync("""DELETE FROM public."LegacyCourseCutoverArchive" """, message: "Final course archive is immutable");
        await RejectAsync("""TRUNCATE public."LegacyCourseCutoverArchive" """, message: "Final course archive is immutable");
        if (references > 0)
            await RejectAsync("""
                UPDATE public."InvoiceLineItems" SET "FeePlanId"=-1 WHERE "FeePlanId" IN
                    (SELECT "Id" FROM public."FeePlans" WHERE "ArchivedCourseId" IS NOT NULL)
                """, "23503", null);
    }
}
