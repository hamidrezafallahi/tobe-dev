using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Services;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>API host whose backups live in a throwaway folder.</summary>
public class BackupApiFactory : InstituteApiFactory
{
    public string BackupDir { get; } = Path.Combine(Path.GetTempPath(), $"li-backup-{Guid.NewGuid():N}");

    protected override IReadOnlyDictionary<string, string?> ExtraConfig =>
        new Dictionary<string, string?> { ["Backup:Directory"] = BackupDir };

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(BackupDir, recursive: true); } catch { /* temp cleanup is best-effort */ }
    }
}

/// <summary>Backup panel API: who may use it, settings, listing, download and delete safety, restore guards.</summary>
public class BackupPanelTests : IClassFixture<BackupApiFactory>
{
    private const string Pw = "ChangeMe!123";
    private readonly BackupApiFactory _factory;
    private readonly HttpClient _client;

    public BackupPanelTests(BackupApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Backup_is_for_director_and_developer_only()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/Backup")).StatusCode);
        foreach (var email in new[] { "staff@institute.local", "teacher@institute.local", "student@institute.local" })
        {
            var token = await LoginAsync(email);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(token, HttpMethod.Get, "/api/Backup")).StatusCode);
        }
        foreach (var email in new[] { "director@institute.local", "developer@institute.local" })
        {
            var token = await LoginAsync(email);
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(token, HttpMethod.Get, "/api/Backup")).StatusCode);
        }
    }

    [Fact]
    public async Task Settings_round_trip_and_are_clamped()
    {
        var director = await LoginAsync("director@institute.local");
        var saved = await DataAsync(await SendAsync(director, HttpMethod.Put, "/api/Backup/settings",
            new { autoEnabled = true, hourUtc = 30, keepCount = 0 }));
        Assert.True(saved.GetProperty("autoEnabled").GetBoolean());
        Assert.Equal(23, saved.GetProperty("hourUtc").GetInt32());
        Assert.Equal(1, saved.GetProperty("keepCount").GetInt32());

        var read = await DataAsync(await SendAsync(director, HttpMethod.Get, "/api/Backup/settings"));
        Assert.Equal(23, read.GetProperty("hourUtc").GetInt32());

        await DataAsync(await SendAsync(director, HttpMethod.Put, "/api/Backup/settings",
            new { autoEnabled = false, hourUtc = 23, keepCount = 7 }));
    }

    [Fact]
    public async Task Listing_download_and_delete_only_touch_backup_files()
    {
        Directory.CreateDirectory(_factory.BackupDir);
        var name = "full_20261024_200005_auto.zip";
        await File.WriteAllBytesAsync(Path.Combine(_factory.BackupDir, name), "zip-bytes"u8.ToArray());
        await File.WriteAllTextAsync(Path.Combine(_factory.BackupDir, "secret.txt"), "not a backup");

        var director = await LoginAsync("director@institute.local");
        var list = await DataAsync(await SendAsync(director, HttpMethod.Get, "/api/Backup"));
        var item = list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("fileName").GetString() == name);
        Assert.Equal("auto", item.GetProperty("kind").GetString());
        Assert.Equal(new DateTime(2026, 10, 24, 20, 0, 5, DateTimeKind.Utc), item.GetProperty("createdAtUtc").GetDateTime().ToUniversalTime());
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("fileName").GetString() == "secret.txt");
        Assert.True(list.GetProperty("totalBytes").GetInt64() >= 9);

        var download = await SendAsync(director, HttpMethod.Get, $"/api/Backup/{name}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("zip-bytes", await download.Content.ReadAsStringAsync());
        var settings = await DataAsync(await SendAsync(director, HttpMethod.Get, "/api/Backup/settings"));
        Assert.Equal(JsonValueKind.String, settings.GetProperty("lastDownloadedUtc").ValueKind);

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(director, HttpMethod.Get, "/api/Backup/secret.txt/download")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(director, HttpMethod.Get, "/api/Backup/..%2Fsecret.txt/download")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(director, HttpMethod.Delete, "/api/Backup/secret.txt")).StatusCode);
        Assert.True(File.Exists(Path.Combine(_factory.BackupDir, "secret.txt")));

        await DataAsync(await SendAsync(director, HttpMethod.Delete, $"/api/Backup/{name}"));
        Assert.False(File.Exists(Path.Combine(_factory.BackupDir, name)));
    }

    [Fact]
    public async Task Restore_needs_the_confirmation_word_and_a_real_full_backup()
    {
        var director = await LoginAsync("director@institute.local");

        var noConfirm = await PostRestoreAsync(director, ZipWith(("readme.txt", "x"u8.ToArray())), confirm: "restore");
        Assert.Equal(HttpStatusCode.BadRequest, noConfirm.StatusCode);
        Assert.Contains("RESTORE", await noConfirm.Content.ReadAsStringAsync());

        var notBackup = await PostRestoreAsync(director, ZipWith(("readme.txt", "x"u8.ToArray())), confirm: "RESTORE");
        Assert.Equal(HttpStatusCode.BadRequest, notBackup.StatusCode);
        Assert.Contains("this_backup_file_is_incomplete", await notBackup.Content.ReadAsStringAsync());

        var staff = await LoginAsync("staff@institute.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await PostRestoreAsync(staff, ZipWith(("a", [1])), "RESTORE")).StatusCode);
    }

    private async Task<HttpResponseMessage> PostRestoreAsync(string token, byte[] zip, string confirm)
    {
        var content = new MultipartFormDataContent
        {
            { new ByteArrayContent(zip), "file", "full_20261024_200005.zip" },
            { new StringContent(confirm), "confirm" },
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Backup/restore") { Content = content };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    internal static byte[] ZipWith(params (string Name, byte[] Bytes)[] entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (entryName, bytes) in entries)
            {
                using var s = zip.CreateEntry(entryName).Open();
                s.Write(bytes);
            }
        }
        return ms.ToArray();
    }

    private async Task<string> LoginAsync(string email)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password = Pw });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string url, object? body = null)
    {
        using var req = new HttpRequestMessage(method, url);
        if (body is not null) req.Content = JsonContent.Create(body);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage res)
    {
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.StatusCode == HttpStatusCode.OK, $"{(int)res.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("data").Clone();
    }
}

/// <summary>Pure parts of the backup service and the site-content domain rules.</summary>
public class SiteSettingsUnitTests
{
    [Theory]
    [InlineData("SET transaction_timeout = 0;", true)]
    [InlineData("SET statement_timeout = 0;", false)]
    [InlineData("-- SET transaction_timeout = 0;", false)]
    public void Restore_script_drops_settings_an_older_server_rejects(string line, bool dropped) =>
        Assert.Equal(dropped, PostgresBackupService.IsUnsupportedSetting(line));

    [Theory]
    [InlineData("full_20261024_200005.zip", true)]
    [InlineData("full_20261024_200005_auto.zip", true)]
    [InlineData("full_20261024_200005_pre.zip", true)]
    [InlineData("backup_20261024_200005.sql", true)]
    [InlineData("../full_20261024_200005.zip", false)]
    [InlineData("full_2026.zip", false)]
    [InlineData("backup-settings.json", false)]
    [InlineData("full_20261024_200005.zip.part", false)]
    public void Only_files_the_service_creates_are_backup_files(string name, bool safe) =>
        Assert.Equal(safe, PostgresBackupService.IsSafeFileName(name));

    [Fact]
    public void Kind_and_time_come_from_the_file_name()
    {
        Assert.Equal("auto", PostgresBackupService.KindOf("full_20261024_200005_auto.zip"));
        Assert.Equal("pre-restore", PostgresBackupService.KindOf("full_20261024_200005_pre.zip"));
        Assert.Equal("full", PostgresBackupService.KindOf("full_20261024_200005.zip"));
        Assert.Equal("database", PostgresBackupService.KindOf("backup_20261024_200005.sql"));
        var at = PostgresBackupService.CreatedAtOf(new FileInfo("full_20261024_200005_auto.zip"));
        Assert.Equal(new DateTime(2026, 10, 24, 20, 0, 5, DateTimeKind.Utc), at);
        Assert.Equal(DateTimeKind.Utc, at.Kind);
    }

    [Fact]
    public void Scheduled_backup_runs_once_a_day_after_the_hour_and_backs_off_after_failure()
    {
        var settings = new BackupSettingsDto { AutoEnabled = true, HourUtc = 23 };
        var beforeHour = new DateTime(2026, 10, 25, 22, 59, 0, DateTimeKind.Utc);
        var afterHour = new DateTime(2026, 10, 25, 23, 5, 0, DateTimeKind.Utc);

        Assert.False(PostgresBackupService.IsScheduledRunDue(settings, beforeHour, null));
        Assert.True(PostgresBackupService.IsScheduledRunDue(settings, afterHour, null));
        Assert.False(PostgresBackupService.IsScheduledRunDue(settings, afterHour, afterHour.AddMinutes(-10)));
        Assert.True(PostgresBackupService.IsScheduledRunDue(settings, afterHour, afterHour.AddHours(-2)));

        settings.LastAutoBackupUtc = afterHour.AddMinutes(-1);
        Assert.False(PostgresBackupService.IsScheduledRunDue(settings, afterHour, null));
        settings.AutoEnabled = false;
        Assert.False(PostgresBackupService.IsScheduledRunDue(settings, afterHour.AddDays(1), null));
    }

    [Fact]
    public void Connection_string_is_parsed_for_the_postgres_tools()
    {
        var c = PostgresBackupService.ParseConnectionString("Host=postgres;Port=5433;Database=LanguageInstituteDb;Username=postgres;Password=p=ss");
        Assert.Equal("postgres", c.Host);
        Assert.Equal(5433, c.Port);
        Assert.Equal("LanguageInstituteDb", c.Database);
        Assert.Equal("p=ss", c.Password);
    }

    [Fact]
    public async Task Restore_unpacks_a_valid_backup_and_refuses_tampered_or_escaping_ones()
    {
        var dump = "pg-dump-bytes"u8.ToArray();
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = 1,
            createdAtUtc = DateTime.UtcNow,
            database = "LanguageInstituteDb",
            dumpSha256 = Convert.ToHexString(SHA256.HashData(dump)),
            uploadsFileCount = 1,
            appVersion = "test",
        });

        var dir = Path.Combine(Path.GetTempPath(), $"li-unpack-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var good = Path.Combine(dir, "good.zip");
            await File.WriteAllBytesAsync(good, BackupPanelTests.ZipWith(
                ("manifest.json", manifest), ("database.dump", dump), ("uploads/library/a.txt", "a"u8.ToArray())));
            var count = await PostgresBackupService.UnpackAndValidateAsync(good, Path.Combine(dir, "db.dump"), Path.Combine(dir, "up1"), CancellationToken.None);
            Assert.Equal(1, count);
            Assert.True(File.Exists(Path.Combine(dir, "up1", "library", "a.txt")));

            var tampered = Path.Combine(dir, "tampered.zip");
            await File.WriteAllBytesAsync(tampered, BackupPanelTests.ZipWith(("manifest.json", manifest), ("database.dump", "changed"u8.ToArray())));
            await Assert.ThrowsAsync<BackupFailedException>(() =>
                PostgresBackupService.UnpackAndValidateAsync(tampered, Path.Combine(dir, "db2.dump"), Path.Combine(dir, "up2"), CancellationToken.None));

            var escaping = Path.Combine(dir, "escaping.zip");
            await File.WriteAllBytesAsync(escaping, BackupPanelTests.ZipWith(
                ("manifest.json", manifest), ("database.dump", dump), ("uploads/../../evil.txt", "x"u8.ToArray())));
            await Assert.ThrowsAsync<BackupFailedException>(() =>
                PostgresBackupService.UnpackAndValidateAsync(escaping, Path.Combine(dir, "db3.dump"), Path.Combine(dir, "up3"), CancellationToken.None));
            Assert.False(File.Exists(Path.Combine(dir, "evil.txt")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("/placement-request", true)]
    [InlineData("placement-request", true)]
    [InlineData("https://example.com/a?b=1", true)]
    [InlineData("mailto:info@example.com", true)]
    [InlineData("tel:+982100000000", true)]
    [InlineData("/a:b", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,hi", false)]
    [InlineData("//evil.example", false)]
    public void Announcement_links_are_site_paths_or_web_addresses(string link, bool ok) =>
        Assert.Equal(ok, AnnouncementBar.IsSafeLink(link));

    [Fact]
    public void Announcement_is_visible_only_inside_its_window()
    {
        var now = new DateTime(2026, 10, 25, 12, 0, 0, DateTimeKind.Utc);
        var bar = AnnouncementBar.Create("پیام", null, null, null, null, null, now.AddHours(-1), now.AddHours(1), 0, null);
        Assert.True(bar.IsVisibleAt(now));
        Assert.False(bar.IsVisibleAt(now.AddHours(2)));
        bar.SetActive(false);
        Assert.False(bar.IsVisibleAt(now));
    }

    [Fact]
    public void Contact_request_normalizes_phone_and_email()
    {
        var c = ContactRequest.Create("سارا", "کریمی", "+98 912 ۱۱۱ ۲۲۳۳", " Sara@Example.COM ", null, null, null, null);
        Assert.Equal("09121112233", c.PhoneNumber);
        Assert.Equal("sara@example.com", c.Email);
        Assert.False(c.IsReviewed);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, ".jpg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, ".png")]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, ".gif")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, ".webp")]
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 }, null)]
    public void Site_images_are_recognized_by_signature(byte[] head, string? ext) =>
        Assert.Equal(ext, LanguageInstitute.Application.Features.SiteContent.SiteImageRules.ExtensionFromSignature(head));

    [Fact]
    public void Theme_palette_needs_six_digit_hex_and_lowercases_it()
    {
        var theme = ThemeSetting.Create("تم", ThemeSetting.DefaultPalette with { Primary = "#ABCDEF" }, null);
        Assert.Equal("#abcdef", theme.PrimaryColor);
        Assert.Throws<LanguageInstitute.Domain.Common.DomainException>(() =>
            ThemeSetting.Create("تم", ThemeSetting.DefaultPalette with { Text = "#abc" }, null));
    }
}
