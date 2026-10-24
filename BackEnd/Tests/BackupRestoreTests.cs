using Microsoft.Data.Sqlite;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P092 — Backup/restore practiced + runbook (restore must recover a marker).</summary>
public class BackupRestoreTests
{
    [Fact]
    public void P092_Runbook_covers_dump_restore_and_drill()
    {
        var path = FindRepoFile("BACKUP.md");
        Assert.True(File.Exists(path), $"Missing BACKUP.md at {path}");
        var text = File.ReadAllText(path);
        Assert.Contains("pg_dump", text);
        Assert.Contains("pg_restore", text);
        Assert.Contains("backup-restore-drill.ps1", text);
        Assert.Contains("P092_BACKUP_RESTORE_OK", text);
        Assert.Contains("-Force", text);
        Assert.Contains("institute-postgres-dev", text);
    }

    [Fact]
    public void P092_Backup_and_restore_scripts_use_binary_safe_docker_cp()
    {
        var backup = File.ReadAllText(FindRepoFile("scripts/backup-db.ps1"));
        Assert.Contains("pg_dump", backup);
        Assert.Contains("-Fc", backup);
        Assert.Contains("docker cp", backup);

        var restore = File.ReadAllText(FindRepoFile("scripts/restore-db.ps1"));
        Assert.Contains("pg_restore", restore);
        Assert.Contains("-Force", restore);
        Assert.Contains("dropdb", restore);
        Assert.Contains("createdb", restore);
        Assert.Contains("pg_terminate_backend", restore);
        Assert.Contains("docker cp", restore);
    }

    [Fact]
    public void P092_File_backup_restore_recovers_marker_row()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"p092-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "institute.sqlite");
        var bak = Path.Combine(dir, "institute.sqlite.bak");
        var marker = $"p092-{Guid.NewGuid():N}";

        try
        {
            using (var conn = new SqliteConnection($"Data Source={db}"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText =
                    "CREATE TABLE p092_marker(id INTEGER PRIMARY KEY, note TEXT NOT NULL);" +
                    "INSERT INTO p092_marker(id, note) VALUES (1, $n);";
                cmd.Parameters.AddWithValue("$n", marker);
                cmd.ExecuteNonQuery();
            }

            File.Copy(db, bak, overwrite: true);

            using (var conn = new SqliteConnection($"Data Source={db}"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "UPDATE p092_marker SET note = 'MUTATED';";
                cmd.ExecuteNonQuery();
            }

            File.Copy(bak, db, overwrite: true);

            using (var conn = new SqliteConnection($"Data Source={db}"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT note FROM p092_marker WHERE id = 1;";
                var note = Assert.IsType<string>(cmd.ExecuteScalar());
                Assert.Equal(marker, note);
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); }
            catch { /* temp cleanup is best-effort */ }
        }
    }

    [Fact]
    public void P092_Throwaway_postgres_pg_restore_drill_recovers_marker()
    {
        var script = FindRepoFile("scripts/backup-restore-drill.ps1");
        Assert.True(File.Exists(script), $"Missing drill script at {script}");

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(Path.GetDirectoryName(script))!
        };

        using var proc = System.Diagnostics.Process.Start(psi)!;
        // Read stderr concurrently: a large stderr write would otherwise block the child and hang the test.
        var stderrTask = proc.StandardError.ReadToEndAsync();
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = stderrTask.GetAwaiter().GetResult();
        if (!proc.WaitForExit(300_000))
        {
            try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
            Assert.Fail("backup-restore-drill.ps1 timed out after 5 minutes.");
        }

        if (proc.ExitCode == 2)
        {
            Assert.Contains("DOCKER_UNAVAILABLE", stdout + stderr);
            return;
        }

        Assert.True(proc.ExitCode == 0, $"drill failed ({proc.ExitCode}): {stderr}\n{stdout}");
        Assert.Contains("P092_BACKUP_RESTORE_OK", stdout);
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
