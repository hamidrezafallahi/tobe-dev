using System.Security.Cryptography;
using System.Text.Json;
using LanguageInstitute.Domain.Entities;

namespace Tobe.LegacyFees;

public sealed record ProgramRow(int Id, bool Deleted);
public sealed record TermRow(int Id, bool Deleted);
public sealed record CourseRow(int Id, int ProgramId, string Name, bool Deleted);
public sealed record ClassRow(int Id, int? CourseId, int? ProgramId, int TermId, string Title, bool Deleted);
public sealed record TariffRow(int Id, int? CourseId, int? ProgramId, int? ClassId, int? TermId,
    string Title, decimal Amount, string Currency, bool Deleted, bool Active);
public sealed record FeeReference(int FeePlanId, int InvoiceLineCount);
public sealed record FeeSnapshot(ProgramRow[] Programs, TermRow[] Terms, CourseRow[] Courses, ClassRow[] Classes,
    TariffRow[] Tariffs, FeeReference[] InvoiceReferences);
public sealed record MigrationIssue(string Code, int[] Ids);
public sealed record ClassDecision(int ClassId, int CourseId, int? ProgramId, int TermId, string Title,
    string Action, int? LegacyFeeId, int? FutureProgramFeeId, string? FeeTitle, decimal? Amount, string? Currency);
public sealed record TariffArchive(int FeePlanId, int CourseId, int? TermId, string Title, decimal Amount, string Currency,
    bool Deleted, bool Active, int InvoiceLineCount, int LiveClassCount);
public sealed record PriceConflict(int ProgramId, int? TermId, int[] FeePlanIds);
public sealed record FeeMigrationReport(int Version, FeeSnapshot Snapshot, MigrationIssue[] Blockers,
    ClassDecision[] Classes, TariffArchive[] LegacyTariffs, PriceConflict[] Conflicts, int[] CoursesWithoutClasses,
    int[] UnassignedClasses)
{
    public bool CanPrepare => Blockers.Length == 0;
}

public static class FeeMigrationPlanner
{
    // Match FeePlanResolver: only IsDeleted is filtered, class scope ignores TermId.
    // Inactive or ambiguous rows are reported, never guessed or silently activated.
    public static FeeMigrationReport Analyze(FeeSnapshot source)
    {
        var data = new FeeSnapshot(source.Programs.OrderBy(x => x.Id).ToArray(), source.Terms.OrderBy(x => x.Id).ToArray(),
            source.Courses.OrderBy(x => x.Id).ToArray(), source.Classes.OrderBy(x => x.Id).ToArray(),
            source.Tariffs.OrderBy(x => x.Id).ToArray(), source.InvoiceReferences.OrderBy(x => x.FeePlanId).ToArray());
        var issues = new List<MigrationIssue>();
        void Issue(string code, IEnumerable<int> ids) => issues.Add(new(code, ids.Order().ToArray()));
        void One(string code, int id) => Issue(code, new[] { id });
        var programs = data.Programs.ToDictionary(x => x.Id);
        var terms = data.Terms.ToDictionary(x => x.Id);
        var courses = data.Courses.ToDictionary(x => x.Id);
        var classes = data.Classes.ToDictionary(x => x.Id);
        var tariffs = data.Tariffs.ToDictionary(x => x.Id);
        var refs = data.InvoiceReferences.ToDictionary(x => x.FeePlanId, x => x.InvoiceLineCount);
        var live = data.Tariffs.Where(x => !x.Deleted).ToArray();
        foreach (var t in live)
        {
            if ((t.ProgramId.HasValue ? 1 : 0) + (t.CourseId.HasValue ? 1 : 0) + (t.ClassId.HasValue ? 1 : 0) != 1
                || t.ProgramId is <= 0 || t.CourseId is <= 0 || t.ClassId is <= 0 || t.TermId is <= 0)
                One("InvalidTariffScope", t.Id);
            if (t.Amount < 0 || t.Currency != FeePlan.DefaultCurrency || string.IsNullOrWhiteSpace(t.Title)
                || t.Title.Length > FeePlan.TitleMaxLength || t.Title != t.Title.Trim()
                || decimal.Round(t.Amount, 2) != t.Amount)
                One("InvalidTariffValue", t.Id);
            if (t.CourseId is int c && (!courses.TryGetValue(c, out var course) || course.Deleted)
                || t.ProgramId is int p && (!programs.TryGetValue(p, out var program) || program.Deleted)
                || t.ClassId is int k && (!classes.TryGetValue(k, out var cls) || cls.Deleted)
                || t.TermId is int r && (!terms.TryGetValue(r, out var term) || term.Deleted))
                One("TariffTargetMissingOrDeleted", t.Id);
            if (!t.Active) One("InactiveTariffStillResolved", t.Id);
        }
        foreach (var g in live.Where(x => x.ClassId.HasValue).GroupBy(x => x.ClassId).Where(g => g.Count() > 1))
            Issue("DuplicateClassTariff", g.Select(x => x.Id));
        foreach (var g in live.Where(x => x.CourseId.HasValue).GroupBy(x => (x.CourseId, x.TermId)).Where(g => g.Count() > 1))
            Issue("DuplicateCourseTariff", g.Select(x => x.Id));
        foreach (var g in live.Where(x => x.ProgramId.HasValue).GroupBy(x => (x.ProgramId, x.TermId)).Where(g => g.Count() > 1))
            Issue("DuplicateProgramTariff", g.Select(x => x.Id));
        foreach (var reference in data.InvoiceReferences.Where(x => !tariffs.ContainsKey(x.FeePlanId)))
            One("MissingHistoricalFeeReference", reference.FeePlanId);

        var decisions = new List<ClassDecision>();
        foreach (var cls in data.Classes.Where(x => !x.Deleted && x.CourseId.HasValue))
        {
            var courseId = cls.CourseId!.Value;
            var validLink = courses.TryGetValue(courseId, out var course) && !course.Deleted
                && cls.ProgramId == course.ProgramId && programs.TryGetValue(course.ProgramId, out var program) && !program.Deleted
                && terms.TryGetValue(cls.TermId, out var term) && !term.Deleted;
            var own = live.Where(t => t.ClassId == cls.Id).ToArray();
            var termCourse = live.Where(t => t.CourseId == courseId && t.TermId == cls.TermId).ToArray();
            var defaultCourse = live.Where(t => t.CourseId == courseId && t.TermId == null).ToArray();
            var termProgram = live.Where(t => cls.ProgramId.HasValue && t.ProgramId == cls.ProgramId && t.TermId == cls.TermId).ToArray();
            var defaultProgram = live.Where(t => cls.ProgramId.HasValue && t.ProgramId == cls.ProgramId && t.TermId == null).ToArray();
            var effective = own.Length > 0 ? own : termCourse.Length > 0 ? termCourse : defaultCourse;
            var fallback = termProgram.Length > 0 ? termProgram : defaultProgram;
            var prior = effective.Length == 1 ? effective[0] : null;
            var future = fallback.Length == 1 ? fallback[0] : null;
            string action;
            if (!validLink)
            {
                One("ClassProgramMappingInvalid", cls.Id);
                action = "ReviewMapping";
            }
            else if (effective.Length > 1 || fallback.Length > 1)
            {
                One("ClassResolutionAmbiguous", cls.Id);
                action = "ReviewDuplicate";
            }
            else if (prior is null)
            {
                // Even when there is no program tariff today, a future program default
                // would price a formerly unpriced class. Never invent zero as a substitute.
                One(future is null ? "UnpricedClassNeedsPolicy" : "UnpricedClassWouldInherit", cls.Id);
                action = "ReviewUnpriced";
            }
            else if (own.Length == 1)
                action = "KeepClassOverride";
            else
                action = "CopyLegacyToClassOverride";
            decisions.Add(new(cls.Id, courseId, cls.ProgramId, cls.TermId, cls.Title, action,
                prior?.Id, future?.Id, prior?.Title, prior?.Amount, prior?.Currency));
        }

        // The archive inventory includes deleted rows and invoice references; original IDs are never
        // changed or reused. A course without classes still represents a pricing decision.
        var archive = data.Tariffs.Where(x => x.CourseId.HasValue).Select(t => new TariffArchive(
            t.Id, t.CourseId!.Value, t.TermId, t.Title, t.Amount, t.Currency, t.Deleted, t.Active,
            refs.GetValueOrDefault(t.Id), data.Classes.Count(c => !c.Deleted && c.CourseId == t.CourseId))).ToArray();
        var conflicts = live.Where(t => t.CourseId is int c && courses.ContainsKey(c))
            .GroupBy(t => (ProgramId: courses[t.CourseId!.Value].ProgramId, t.TermId))
            .Where(g => g.Select(x => (x.Title, x.Amount, x.Currency)).Distinct().Count() > 1)
            .OrderBy(g => g.Key.ProgramId).ThenBy(g => g.Key.TermId)
            .Select(g => new PriceConflict(g.Key.ProgramId, g.Key.TermId, g.Select(x => x.Id).Order().ToArray())).ToArray();
        var unused = data.Courses.Where(c => !c.Deleted && !data.Classes.Any(k => !k.Deleted && k.CourseId == c.Id))
            .Select(c => c.Id).ToArray();
        var unassigned = data.Classes.Where(c => !c.Deleted && c.CourseId is null && c.ProgramId is null)
            .Select(c => c.Id).ToArray();
        return new(1, data, issues.OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Ids.First()).ToArray(),
            decisions.ToArray(), archive, conflicts, unused, unassigned);
    }

    public static string Fingerprint(FeeMigrationReport report) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(report))).ToLowerInvariant();

    // Pure preparation: no SaveChanges or database mutation. The later cutover must run
    // under maintenance isolation, reread the snapshot and match the reviewed fingerprint.
    public static FeePlan[] PrepareOverrides(FeeSnapshot fresh, string reviewedFingerprint, int? actorId = null)
    {
        var report = Analyze(fresh);
        if (!string.Equals(Fingerprint(report), reviewedFingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException("Fee migration review is stale.");
        if (!report.CanPrepare)
            throw new InvalidOperationException("Fee migration has unresolved blockers.");
        return report.Classes.Where(x => x.Action == "CopyLegacyToClassOverride")
            .Select(x => FeePlan.ForClass(x.ClassId, x.FeeTitle!, x.Amount!.Value, x.TermId, x.Currency, actorId))
            .ToArray();
    }
}
