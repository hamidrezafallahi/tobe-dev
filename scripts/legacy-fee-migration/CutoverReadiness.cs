using System.Data;
using LanguageInstitute.Application.Capabilities.PublicContent;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.PublicSite;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tobe.LegacyFees;

public sealed record ReadinessIssue(string Code, int[] Ids);
public sealed record PublicRouteCandidate(int CourseId, int? ProgramId, string SourcePath, string? TargetPath,
    bool CompatibleCandidate, string Reason, string Language, string Level);
public sealed record PublicVisibilityEvidence(int[] LostPlacementClasses, int[] NewlyVisibleClasses,
    int[] ChangedPlacementClasses, int[] RestMcpMismatchClasses, int[] RestMcpMismatchPrograms,
    PublicRouteCandidate[] Routes, ReadinessIssue[] Blockers)
{
    public bool PublicParity => Blockers.Length == 0;
}
public sealed record CutoverReadinessReport(string SourceFingerprint, string[] CourseForeignKeys,
    int LegacyClassCount, int LegacyFeeCount, int LegacyWeightCount, int LegacyProfileCount,
    int LegacyGrammarCount, int HistoricalAudienceCount, ReadinessIssue[] DataBlockers,
    int[] PublicLegacyClassIds, PublicRouteCandidate[] CurrentRouteCandidates,
    string[] OutstandingReleaseGates)
{
    // An inventory or rollback rehearsal alone can never authorize destructive DDL.
    public bool PhysicalRemovalAuthorized => false;
}

public static class CutoverReadiness
{
    internal sealed record Snapshot(PublicCourseCardDto[] Courses, PublicProgramCardDto[] Programs,
        PublicPlacementClassDto[] Placement, int[] RestMcpMismatchClasses, int[] RestMcpMismatchPrograms);

    internal static async Task<Snapshot> CaptureAsync(AppDbContext db, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Consistent snapshot required for readiness.");
        db.ChangeTracker.Clear();
        var services = new ServiceCollection();
        services.AddSingleton(db);
        services.AddSingleton<ICourseClassRepository, CourseClassRepository>();
        services.AddSingleton<IAcademicProgramRepository, AcademicProgramRepository>();
        services.AddSingleton<ICoursePublicProfileRepository, CoursePublicProfileRepository>();
        services.AddSingleton<IFeePlanRepository, FeePlanRepository>();
        services.AddSingleton<IClassScheduleRepository, ClassScheduleRepository>();
        services.AddSingleton<ITeacherProfileRepository, TeacherProfileRepository>();
        await using var provider = services.BuildServiceProvider();
        var uow = new UnitOfWork(provider);

        // Invoke the same application handlers used by the public REST and MCP transports.
        var courses = await new GetPublicCoursesQueryHandler(uow).Handle(new(null, null), ct);
        var programs = await new GetPublicProgramsQueryHandler(uow).Handle(new(null, null), ct);
        if (!courses.IsSuccess || courses.Data is null || !programs.IsSuccess || programs.Data is null)
            throw new InvalidOperationException("Public catalog readiness query failed.");

        var placement = new List<PublicPlacementClassDto>();
        var ids = await db.CourseClasses.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        var placementHandler = new GetPublicPlacementClassQueryHandler(uow);
        foreach (var id in ids)
        {
            var result = await placementHandler.Handle(new(id), ct);
            if (result.IsSuccess && result.Data is not null) placement.Add(result.Data);
            else if (result.StatusCode != 404)
                throw new InvalidOperationException("Unexpected public placement readiness response.");
        }

        // Exhaust the real bounded MCP cursors instead of comparing only the first page.
        var mcpPrograms = new List<ProgramCatalogCard>();
        var programHandler = new ListPublishedProgramsHandler(uow);
        int cursor = 0;
        while (true)
        {
            var page = await programHandler.Handle(new(null, cursor, 20), ct);
            if (!page.Ok || page.Data is null)
                throw new InvalidOperationException("MCP program readiness query failed.");
            mcpPrograms.AddRange(page.Data.Records);
            if (page.Data.NextAfterId is not int next) break;
            if (next <= cursor) throw new InvalidOperationException("Non-advancing MCP program cursor.");
            cursor = next;
        }
        var mismatchPrograms = new HashSet<int>(programs.Data.Select(x => x.Id));
        mismatchPrograms.SymmetricExceptWith(mcpPrograms.Select(x => x.Id));
        foreach (var item in mcpPrograms)
        {
            var rest = programs.Data.SingleOrDefault(x => x.Id == item.Id);
            if (rest is not null && (rest.Language != item.Language || item.Path != $"/programs/{item.Id}"))
                mismatchPrograms.Add(item.Id);
        }

        var mismatchClasses = new HashSet<int>();
        var classHandler = new ListPublishedProgramClassesHandler(uow);
        var detailHandler = new GetPublicProgramQueryHandler(uow);
        foreach (var program in programs.Data)
        {
            var detail = await detailHandler.Handle(new(program.Id), ct);
            if (!detail.IsSuccess || detail.Data is null)
                throw new InvalidOperationException("Public program detail readiness query failed.");
            var rest = detail.Data.OpenClasses.ToDictionary(x => x.Id);
            var direct = placement.Where(x => x.ProgramId == program.Id && x.CourseId is null).ToDictionary(x => x.ClassId);
            var cards = new List<ProgramOfferingCard>();
            cursor = 0;
            while (true)
            {
                var page = await classHandler.Handle(new(program.Id, null, cursor, 20), ct);
                if (!page.Ok || page.Data is null)
                    throw new InvalidOperationException("MCP class readiness query failed.");
                cards.AddRange(page.Data.Records);
                if (page.Data.NextAfterId is not int next) break;
                if (next <= cursor) throw new InvalidOperationException("Non-advancing MCP class cursor.");
                cursor = next;
            }
            var mcp = cards.ToDictionary(x => x.Id);
            foreach (var id in rest.Keys.Concat(direct.Keys).Concat(mcp.Keys).Distinct())
            {
                if (!rest.TryGetValue(id, out var r) || !direct.TryGetValue(id, out var p) ||
                    !mcp.TryGetValue(id, out var m) || m.ProgramId != program.Id ||
                    m.Path != $"/programs/{program.Id}#class-{id}" ||
                    r.Level != m.Level || p.Level != m.Level || r.SeatsLeft != m.SeatsLeft ||
                    p.SeatsLeft != m.SeatsLeft || r.SessionCount != m.SessionCount ||
                    r.DurationMinutes != m.DurationMinutes || r.DeliveryMode != m.DeliveryMode ||
                    r.Format != m.Format || p.DeliveryMode != m.DeliveryMode || p.Format != m.Format ||
                    r.FeeAmount != m.FeeAmount || r.FeeCurrency != m.FeeCurrency)
                    mismatchClasses.Add(id);
            }
            if (program.OpenClassCount != rest.Count)
                mismatchPrograms.Add(program.Id);
        }

        db.ChangeTracker.Clear();
        return new(courses.Data.OrderBy(x => x.Id).ToArray(), programs.Data.OrderBy(x => x.Id).ToArray(),
            placement.OrderBy(x => x.ClassId).ToArray(), mismatchClasses.Order().ToArray(),
            mismatchPrograms.Order().ToArray());
    }

    private static PublicRouteCandidate[] Routes(Snapshot original, Snapshot current)
    {
        return original.Courses.Select(course =>
        {
            var target = current.Programs.SingleOrDefault(x => x.Id == course.ProgramId);
            var stillLegacy = current.Courses.SingleOrDefault(x => x.Id == course.Id);
            // Same eligibility as FrontEnd/lib/programSeo.ts, except operator approval
            // is deliberately NOT inferred from the data. A candidate is not a redirect.
            var reason = target is null ? "PublishedProgramMissing" :
                stillLegacy is null ? "LegacyRouteNoLongerReadable" :
                stillLegacy.OpenClassCount != 0 ? "OpenLegacyClassesRemain" :
                !string.Equals(target.Language.Trim(), course.Language.Trim(), StringComparison.OrdinalIgnoreCase) ? "LanguageMismatch" :
                !target.Levels.Contains(course.LevelCode) ? "LevelNotOffered" : "ExplicitRouteReviewRequired";
            return new PublicRouteCandidate(course.Id, course.ProgramId, $"/courses/{course.Id}",
                course.ProgramId is int id ? $"/programs/{id}" : null, reason == "ExplicitRouteReviewRequired", reason, course.Language, course.LevelCode);
        }).OrderBy(x => x.CourseId).ToArray();
    }

    internal static PublicVisibilityEvidence Compare(Snapshot before, Snapshot after)
    {
        var old = before.Placement.ToDictionary(x => x.ClassId);
        var current = after.Placement.ToDictionary(x => x.ClassId);
        var lost = old.Keys.Except(current.Keys).Order().ToArray();
        var added = current.Keys.Except(old.Keys).Order().ToArray();
        var changed = old.Keys.Intersect(current.Keys).Where(id =>
        {
            var a = old[id]; var b = current[id];
            return a.ProgramId != b.ProgramId || a.Title != b.Title || a.Level != b.Level ||
                !string.Equals(a.Language.Trim(), b.Language.Trim(), StringComparison.OrdinalIgnoreCase) ||
                a.TermName != b.TermName || a.SeatsLeft != b.SeatsLeft || a.DeliveryMode != b.DeliveryMode ||
                a.Format != b.Format || b.CourseId is not null;
        }).Order().ToArray();
        var mismatchClasses = before.RestMcpMismatchClasses.Concat(after.RestMcpMismatchClasses).Distinct().Order().ToArray();
        var mismatchPrograms = before.RestMcpMismatchPrograms.Concat(after.RestMcpMismatchPrograms).Distinct().Order().ToArray();
        var issues = new List<ReadinessIssue>();
        void Issue(string code, int[] ids) { if (ids.Length != 0) issues.Add(new(code, ids)); }
        Issue("LostPublicPlacement", lost);
        Issue("UnexpectedPublicExposure", added);
        Issue("ChangedPublicPlacement", changed);
        Issue("RestMcpClassMismatch", mismatchClasses);
        Issue("RestMcpProgramMismatch", mismatchPrograms);
        var routes = Routes(before, after);
        Issue("LegacyRouteNotCompatible", routes.Where(x => !x.CompatibleCandidate).Select(x => x.CourseId).ToArray());
        Issue("LegacyRouteApprovalOutstanding", routes.Where(x => x.CompatibleCandidate).Select(x => x.CourseId).ToArray());
        return new(lost, added, changed, mismatchClasses, mismatchPrograms, routes, issues.ToArray());
    }

    public static async Task<CutoverReadinessReport> ReportAsync(AppDbContext db, string expected, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(expected) || db.Database.ProviderName != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new InvalidOperationException("Explicit PostgreSQL database identity required.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL search_path = pg_catalog, public", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL row_security = off", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '60s'", ct);
        await FeeReportReader.ValidateTargetAsync(db, expected, ct);
        var manifest = await LegacyCutover.ReadAsync(db, ct);
        var snapshot = await CaptureAsync(db, ct);
        var blockers = manifest.Blockers.Concat(manifest.Fees.Blockers)
            .Select(x => new ReadinessIssue(x.Code, x.Ids)).ToList();
        if (snapshot.RestMcpMismatchClasses.Length != 0)
            blockers.Add(new("RestMcpClassMismatch", snapshot.RestMcpMismatchClasses));
        if (snapshot.RestMcpMismatchPrograms.Length != 0)
            blockers.Add(new("RestMcpProgramMismatch", snapshot.RestMcpMismatchPrograms));
        var legacyFeeCount = await db.FeePlans.IgnoreQueryFilters().CountAsync(x => x.CourseId != null, ct);
        var report = new CutoverReadinessReport(LegacyCutover.Fingerprint(manifest), manifest.ForeignKeys,
            manifest.Classes.Count(x => x.CourseId.HasValue), legacyFeeCount,
            manifest.WeightRows.Count(x => x.CourseId.HasValue), manifest.Profiles.Length,
            manifest.Grammar.Length, manifest.Audiences.Length, blockers.ToArray(),
            snapshot.Placement.Where(x => x.CourseId.HasValue).Select(x => x.ClassId).ToArray(),
            Routes(snapshot, snapshot),
            ["ActualBackupRestoreReconciliation", "ReviewedPublicationAndRoutePlan", "LegacyWriteRetirement",
             "DomainAndApplicationConsumerCutover", "FrontendAndMcpContractAcceptance",
             "PersistentTransferAndHistoricalFeeReferencePolicy", "FinalSchemaRemovalAndReleaseApproval"]);
        await tx.RollbackAsync(ct);
        return report;
    }
}
