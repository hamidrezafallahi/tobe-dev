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
}
