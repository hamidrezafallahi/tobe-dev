using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Tobe.LegacyFees;

var readOnly = args.Length == 1 && (args[0] == "--report" || args[0] == "--cutover-report" || args[0] == "--readiness-report");
var rehearsal = args.Length == 2 && (args[0] == "--rehearse-reviewed" || args[0] == "--rehearse-final-schema");
var routeReview = args.Length == 3 && args[0] == "--review-redirects";
var applyDisposable = args.Length == 3 && args[0] == "--apply-final-schema-to-disposable-restore";
var applyReviewed = args.Length == 7 && args[0] == "--apply-reviewed-final-schema"
    && args[6] == "--confirm-backup-and-restore-reviewed";
var initializeEmpty = args.Length == 5 && args[0] == "--initialize-empty-final-schema" && args[4] == "--confirm-empty-database";
if (!readOnly && !rehearsal && !routeReview && !applyDisposable && !applyReviewed && !initializeEmpty)
{
    Console.Error.WriteLine("Use --report, --cutover-report, --readiness-report, or --rehearse-reviewed / --rehearse-final-schema <review.json> (disposable rollback only). Use --review-redirects <review.json> <routes.json> to export a reviewed route manifest. Use --apply-final-schema-to-disposable-restore <review.json> <routes.json> only on the fixed isolated restore. For an explicitly approved release use --apply-reviewed-final-schema <review.json> <routes.json> <host> <port> <database> --confirm-backup-and-restore-reviewed. Fresh database: --initialize-empty-final-schema <host> <port> <database> --confirm-empty-database.");
    return 2;
}
var connection = Environment.GetEnvironmentVariable("TOBE_FEE_REPORT_CONNECTION");
var expected = Environment.GetEnvironmentVariable("TOBE_FEE_REPORT_DATABASE");
if (string.IsNullOrWhiteSpace(connection) || string.IsNullOrWhiteSpace(expected))
{
    Console.Error.WriteLine("Set TOBE_FEE_REPORT_CONNECTION and TOBE_FEE_REPORT_DATABASE.");
    return 2;
}
try
{
    AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
    using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));
    var ct = deadline.Token;
    await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
    if (initializeEmpty)
    {
        if (!int.TryParse(args[2], out var port) || !string.Equals(args[3], expected, StringComparison.Ordinal))
            throw new InvalidOperationException("Explicit fresh database or port does not match the configured target.");
        await ReviewedCutover.InitializeEmptyFinalSchemaAsync(db, args[1], port, expected, ct);
        Console.WriteLine(JsonSerializer.Serialize(new { database = expected, finalSchemaInitialized = true, deploymentAuthorized = false }));
        return 0;
    }
    if (rehearsal || routeReview || applyDisposable || applyReviewed)
    {
        await using var reviewFile = File.OpenRead(args[1]);
        var review = await JsonSerializer.DeserializeAsync<CutoverReview>(reviewFile,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                RespectRequiredConstructorParameters = true,
                UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
            }, ct) ?? throw new InvalidOperationException("Explicit review required.");
        if (routeReview || applyDisposable || applyReviewed)
        {
            await using var routeFile = File.OpenRead(args[2]);
            var approval = await JsonSerializer.DeserializeAsync<RouteReview>(routeFile,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    RespectRequiredConstructorParameters = true,
                    UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
                }, ct) ?? throw new InvalidOperationException("Explicit route review required.");
            if (applyDisposable || applyReviewed)
            {
                if (applyReviewed && (!int.TryParse(args[4], out _) || !string.Equals(args[5], expected, StringComparison.Ordinal)))
                    throw new InvalidOperationException("Explicit release database or port does not match the configured target.");
                var applied = applyDisposable
                    ? await ReviewedCutover.ApplyFinalSchemaToDisposableRestoreAsync(db, expected, review, approval, ct)
                    : await ReviewedCutover.ApplyReviewedFinalSchemaAsync(db, args[3], int.Parse(args[4]), args[5], review, approval, ct);
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    database = expected, committedToDisposableRestore = applyDisposable,
                    committedReviewedCutover = true, deploymentAuthorized = false,
                    schema = applied.Result.Schema, routes = applied.Routes
                }, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                return 0;
            }
            var final = await ReviewedCutover.RehearseFinalSchemaAsync(db, expected, review, ct);
            var manifest = ReviewedRouteManifest.Build(review, final.Reconciliation, approval);
            // stdout is the portable artifact only. This never activates it.
            Console.WriteLine(JsonSerializer.Serialize(manifest, new JsonSerializerOptions
            {
                WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
            return 0;
        }
        if (args[0] == "--rehearse-final-schema")
        {
            var schema = await ReviewedCutover.RehearseFinalSchemaAsync(db, expected, review, ct);
            Console.WriteLine(JsonSerializer.Serialize(new { database = expected, rolledBack = true, result = schema },
                new JsonSerializerOptions { WriteIndented = true }));
            // SQL-only evidence is not final application/route/production approval.
            return 3;
        }
        var result = await ReviewedCutover.RehearseAsync(db, expected, review, ct);
        Console.WriteLine(JsonSerializer.Serialize(new { database = expected, rolledBack = true, result },
            new JsonSerializerOptions { WriteIndented = true }));
        return result.Readiness.PublicParity ? 0 : 3;
    }
    if (args[0] == "--readiness-report")
    {
        var readiness = await CutoverReadiness.ReportAsync(db, expected, ct);
        Console.WriteLine(JsonSerializer.Serialize(new { database = expected, readiness },
            new JsonSerializerOptions { WriteIndented = true }));
        // Inventory is never authorization for removal, even when data blockers are empty.
        return 3;
    }
    if (args[0] == "--cutover-report")
    {
        var cutover = await LegacyCutover.ReportAsync(db, expected, ct);
        Console.WriteLine(JsonSerializer.Serialize(new { database = expected, fingerprint = LegacyCutover.Fingerprint(cutover), report = cutover },
            new JsonSerializerOptions { WriteIndented = true }));
        return cutover.CanPrepare ? 0 : 3;
    }
    var report = await FeeReportReader.ReadAsync(db, expected, ct);
    Console.WriteLine(JsonSerializer.Serialize(new { database = expected, fingerprint = FeeMigrationPlanner.Fingerprint(report), report },
        new JsonSerializerOptions { WriteIndented = true }));
    return report.CanPrepare ? 0 : 3;
}
catch (InvalidOperationException ex) when (ex.Message.StartsWith("PC05C reconciliation failed:", StringComparison.Ordinal) ||
    ex.Message.StartsWith("PC06C final schema failed:", StringComparison.Ordinal) ||
    ex.Message.StartsWith("PC06D route review failed:", StringComparison.Ordinal))
{
    // Only controlled reconciliation diagnostics (table/constraint or class ID), not raw SQL or rows.
    Console.Error.WriteLine(ex.Message);
    return 3;
}
catch (Exception ex)
{
    // No connection strings, SQL details, database rows or credentials in diagnostic logs.
    Console.Error.WriteLine("Legacy migration tool failed closed (" + ex.GetType().Name + "). Verify target, SELECT grants and schema.");
    return 2;
}
