using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Tobe.LegacyFees;

if (!args.SequenceEqual(new[] { "--report" }))
{
    Console.Error.WriteLine("Only --report is supported. No operational write or cutover command exists.");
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
    var report = await FeeReportReader.ReadAsync(db, expected, ct);
    Console.WriteLine(JsonSerializer.Serialize(new { database = expected, fingerprint = FeeMigrationPlanner.Fingerprint(report), report },
        new JsonSerializerOptions { WriteIndented = true }));
    return report.CanPrepare ? 0 : 3;
}
catch (Exception ex)
{
    // No connection strings, SQL details, database rows or credentials in diagnostic logs.
    Console.Error.WriteLine("Fee report failed closed (" + ex.GetType().Name + "). Verify target, SELECT grants and schema.");
    return 2;
}
