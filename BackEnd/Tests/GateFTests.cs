using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// P100 — Gate F checklist. Public claim stays withheld until PILOT_P098 field table is signed.
/// </summary>
public class GateFTests
{
    [Fact]
    public void P100_Gate_F_checklist_withholds_public_claim_until_field_pilot()
    {
        var gateF = File.ReadAllText(FindRepoFile("GATE_F.md"));
        Assert.Contains("P100_PUBLIC_CLAIM_WITHHELD", gateF, StringComparison.Ordinal);
        Assert.DoesNotContain("P100_PUBLIC_CLAIM_ALLOWED", gateF, StringComparison.Ordinal);
        Assert.Contains("مجاز نیست", gateF, StringComparison.Ordinal);
        Assert.Contains("PRODUCT", gateF, StringComparison.Ordinal);
        Assert.Contains("Audit", gateF, StringComparison.Ordinal);
        Assert.Contains("Certificate", gateF, StringComparison.Ordinal);
        Assert.Contains("Backup", gateF, StringComparison.Ordinal);
        Assert.Contains("Sev-1", gateF, StringComparison.Ordinal);
        Assert.Contains("PilotP098Tests", gateF, StringComparison.Ordinal);
        Assert.Contains("Staff", gateF, StringComparison.Ordinal);
        Assert.Contains("Placement", gateF, StringComparison.Ordinal);
        Assert.Contains("Invoice", gateF, StringComparison.Ordinal);
        Assert.Contains("Join", gateF, StringComparison.Ordinal);
        Assert.Contains("PILOT_P098.md", gateF, StringComparison.Ordinal);
        Assert.Contains("GateFTests", gateF, StringComparison.Ordinal);
    }

    [Fact]
    public void P100_Field_three_class_table_and_roadmap_gate_f_stay_unsigned()
    {
        var pilot = File.ReadAllText(FindRepoFile("PILOT_P098.md"));
        Assert.Contains("چک‌لیست میدانی", pilot, StringComparison.Ordinal);
        Assert.Contains("☐", pilot, StringComparison.Ordinal);

        var roadmap = File.ReadAllText(FindRepoFile("ROADMAP.md"));
        var gateFStart = roadmap.IndexOf("### Gate F", StringComparison.Ordinal);
        Assert.True(gateFStart >= 0, "Missing ROADMAP Gate F section");
        var nextHeading = roadmap.IndexOf("### ", gateFStart + 1, StringComparison.Ordinal);
        var section = nextHeading > gateFStart
            ? roadmap[gateFStart..nextHeading]
            : roadmap[gateFStart..];
        Assert.Contains("- [ ] مسیر ۹ قدمی PRODUCT §8 روی ≥۳ کلاس واقعی", section, StringComparison.Ordinal);
        Assert.Contains("- [ ] Sev-1 = 0", section, StringComparison.Ordinal);
        Assert.DoesNotContain("- [x] مسیر ۹ قدمی", section, StringComparison.Ordinal);
    }

    [Fact]
    public void P100_Code_evidence_files_for_gate_f_checklist_exist()
    {
        Assert.True(File.Exists(FindRepoFile("BackEnd/Tests/PilotP098Tests.cs")));
        Assert.True(File.Exists(FindRepoFile("BackEnd/Tests/AuditLogTests.cs")));
        Assert.True(File.Exists(FindRepoFile("BackEnd/Tests/AttendanceCertificateTests.cs")));
        Assert.True(File.Exists(FindRepoFile("BackEnd/Tests/BackupRestoreTests.cs")));
        Assert.True(File.Exists(FindRepoFile("FREEZE_P099.md")));
        Assert.True(File.Exists(FindRepoFile("BACKUP.md")));
    }

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
                return candidate;
            if (File.Exists(Path.Combine(dir.FullName, "ROADMAP.md")))
                return Path.Combine(dir.FullName, relative);
            dir = dir.Parent;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", relative));
    }
}
