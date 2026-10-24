using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P090 — Jalali Staff term/invoice date helpers (mirrors FrontEnd smoke).</summary>
public class JalaliDateTests
{
    [Fact]
    public void P090_Frontend_jalali_smoke_script_exists_and_passes()
    {
        var script = FindRepoFile("FrontEnd/scripts/jalali-date-smoke.mjs");
        Assert.True(File.Exists(script), $"Missing {script}");

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "node",
            Arguments = $"\"{script}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(script)!
        };
        using var proc = System.Diagnostics.Process.Start(psi)!;
        // Read stderr concurrently: a large stderr write would otherwise block the child and hang the test.
        var stderrTask = proc.StandardError.ReadToEndAsync();
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = stderrTask.GetAwaiter().GetResult();
        proc.WaitForExit(60_000);
        Assert.True(proc.ExitCode == 0, $"smoke failed: {stderr}\n{stdout}");
        Assert.Contains("P090_JALALI_DATE_OK", stdout);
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
