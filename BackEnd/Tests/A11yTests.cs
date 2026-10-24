using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P094 — accessibility baseline checklist (mirrors FrontEnd smoke:a11y).</summary>
public class A11yTests
{
    [Fact]
    public void P094_Frontend_a11y_smoke_script_exists_and_passes()
    {
        var script = FindRepoFile("FrontEnd/scripts/a11y-smoke.mjs");
        Assert.True(File.Exists(script), $"Missing {script}");
        Assert.True(File.Exists(FindRepoFile("A11Y.md")), "Missing A11Y.md checklist");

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
        Assert.Contains("P094_A11Y_OK", stdout);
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
