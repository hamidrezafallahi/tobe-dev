namespace Tobe.LegacyFees;

public sealed record RouteApproval(int CourseId, int ProgramId);
public sealed record RouteReview(string SourceFingerprint, string ReviewFingerprint, RouteApproval[] Routes);
public sealed record ApprovedLegacyRoute(int CourseId, int ProgramId, string Language, string Level);
public sealed record LegacyRouteManifest(int Version, string SourceFingerprint, string ReviewFingerprint, ApprovedLegacyRoute[] Routes);

// The manifest is a portable release artifact, not proof of actual production approval.
// It intentionally contains no personal data, raw URLs, draft profiles or arbitrary targets.
public static class ReviewedRouteManifest
{
    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException("PC06D route review failed: " + reason);
    }

    public static LegacyRouteManifest Build(CutoverReview source, ReconciledCutover evidence, RouteReview review)
    {
        Require(review.Routes is not null, "explicit route approvals required");
        Require(review.SourceFingerprint == source.SourceFingerprint &&
            review.ReviewFingerprint == evidence.Staging.ReviewFingerprint, "stale source or reconciliation review");
        Require(evidence.Readiness.Blockers.All(b => b.Code == "LegacyRouteApprovalOutstanding"),
            "unresolved public visibility or incompatible routes");
        var candidates = evidence.Readiness.Routes.OrderBy(r => r.CourseId).ToArray();
        var approvals = review.Routes!.OrderBy(r => r.CourseId).ToArray();
        Require(candidates.Length == approvals.Length &&
            candidates.Select(r => r.CourseId).SequenceEqual(approvals.Select(r => r.CourseId)),
            "approve each original public course exactly once");
        var routes = new List<ApprovedLegacyRoute>();
        for (var i = 0; i < candidates.Length; i++)
        {
            var c = candidates[i]; var a = approvals[i];
            Require(c.CompatibleCandidate && c.ProgramId == a.ProgramId && a.CourseId > 0 && a.ProgramId > 0 &&
                c.SourcePath == $"/courses/{a.CourseId}" && c.TargetPath == $"/programs/{a.ProgramId}" &&
                !string.IsNullOrWhiteSpace(c.Language) && c.Language.Length <= 60 &&
                !string.IsNullOrWhiteSpace(c.Level) && c.Level.Length <= 50, "route is not the reviewed compatible pair");
            routes.Add(new(a.CourseId, a.ProgramId, c.Language, c.Level));
        }
        return new(1, source.SourceFingerprint, evidence.Staging.ReviewFingerprint, routes.ToArray());
    }
}
