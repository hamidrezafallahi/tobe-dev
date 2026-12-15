using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Persistence;

public static class ProgramSchemaCompatibility
{
    // Check before Migrate or Seed; older pre-archive installations and fresh databases
    // are not rejected. The final DDL is not compatible with this legacy-model binary.
    public static async Task RequireLegacyCompatibleAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (!db.Database.IsNpgsql()) return;
        var cutoverDetected = await db.Database.SqlQueryRaw<bool>("""
            SELECT (
                (to_regclass('public."LegacyCourseCutoverArchive"') IS NOT NULL AND
                  (to_regclass('public."Courses"') IS NULL OR to_regclass('public."CoursePublicProfiles"') IS NULL))
                OR EXISTS (
                    SELECT 1 FROM pg_catalog.pg_attribute a
                    JOIN pg_catalog.pg_class t ON t.oid=a.attrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
                    WHERE n.nspname='public' AND t.relname IN ('FeePlans','GradebookWeightPolicies')
                        AND a.attname='ArchivedCourseId' AND a.attnum>0 AND NOT a.attisdropped
                )
            ) AS "Value"
            """).SingleAsync(ct);
        if (cutoverDetected)
            throw new InvalidOperationException("Program final schema requires the matching final application model; legacy startup refused.");
    }

    // Required by the actual API before seed or background work. This is a startup
    // guard, not a substitute for the reviewed source/destination data reconciliation.
    public const string FinalMigrationId = "20261213230000_FinalProgramCutover";
    public const string ReviewedLegacyHead = "20261213150000_StudioArticleIntegration";

    public static async Task RequireFinalCompatibleAsync(AppDbContext db, CancellationToken ct = default)
    {
        await RequireFinalPhysicalCompatibleAsync(db, ct);
        var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        if (!applied.Contains(FinalMigrationId) || !applied.Contains(ReviewedLegacyHead))
            throw new InvalidOperationException("Reviewed final Program migration history is required; final startup refused.");
    }

    // Rollback rehearsals use this physical gate before recording the final migration.
    public static async Task RequireFinalPhysicalCompatibleAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (!db.Database.IsNpgsql())
            throw new InvalidOperationException("Final Program startup requires PostgreSQL.");

        var compatible = await db.Database.SqlQueryRaw<bool>("""
            SELECT (
                to_regclass('public."Courses"') IS NULL
                AND to_regclass('public."CoursePublicProfiles"') IS NULL
                AND to_regclass('public."LegacyCourseCutoverArchive"') IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema='public' AND
                       ((table_name IN ('CourseClasses','FeePlans','GradebookWeightPolicies') AND column_name='CourseId')
                         OR (table_name='GrammarLessons' AND column_name='RelatedCourseId'))
                )
                AND (SELECT count(*) FROM information_schema.columns
                    WHERE table_schema='public' AND table_name='CourseClasses' AND is_nullable='NO'
                      AND column_name IN ('ProgramId','PlannedSessionCount','SessionDurationMinutes'))=3
                AND (SELECT count(*) FROM information_schema.columns
                    WHERE table_schema='public' AND table_name IN ('FeePlans','GradebookWeightPolicies')
                      AND column_name='ArchivedCourseId')=2
                AND (SELECT count(*) FROM pg_catalog.pg_constraint c
                    JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
                    WHERE n.nspname='public' AND c.convalidated AND
                      ((t.relname='CourseClasses' AND c.conname='CK_CourseClasses_FinalPlan')
                      OR (t.relname='FeePlans' AND c.conname='CK_FeePlans_FinalScope')
                      OR (t.relname='GradebookWeightPolicies' AND c.conname='CK_GradebookWeightPolicies_FinalScope')
                      OR (t.relname='InvoiceLineItems' AND c.conname='FK_InvoiceLineItems_FeePlans_FeePlanId'
                          AND c.contype='f' AND c.confdeltype='r' AND c.confrelid=to_regclass('public."FeePlans"'))))=4
                AND (SELECT count(*) FROM pg_catalog.pg_trigger g
                    JOIN pg_catalog.pg_class t ON t.oid=g.tgrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
                    WHERE n.nspname='public' AND NOT g.tgisinternal AND g.tgenabled IN ('O','A') AND
                      ((t.relname='FeePlans' AND g.tgname IN ('TR_FeePlans_ArchivedCourseImmutable','TR_FeePlans_NoTruncate'))
                      OR (t.relname='GradebookWeightPolicies' AND g.tgname IN ('TR_GradebookWeights_ArchivedCourseImmutable','TR_GradebookWeights_NoTruncate'))
                      OR (t.relname='LegacyCourseCutoverArchive' AND g.tgname IN ('TR_LegacyCourseArchive_Immutable','TR_LegacyCourseArchive_NoTruncate'))))=6
            ) AS "Value"
            """).SingleAsync(ct);
        if (!compatible || !(await db.Database.GetAppliedMigrationsAsync(ct)).Contains(ReviewedLegacyHead))
            throw new InvalidOperationException("Reviewed final Program schema is required; final startup refused.");
    }
}
