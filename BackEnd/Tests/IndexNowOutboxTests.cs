using System.Net;
using System.Text.Json;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class IndexNowOutboxTests
{
    [Fact]
    public async Task Outbox_is_in_content_transaction_and_rollback_cannot_notify()
    {
        await using var f = await Fixture.Create();
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync();
            db.Courses.Add(Course.Create("English", "EN"));
            await db.SaveChangesAsync();
            Assert.Equal(1, await db.IndexNowOutbox.CountAsync());
            Assert.False(await f.Worker().DispatchOnceAsync(default));
            Assert.Equal(0, f.Http.Calls);
            await tx.RollbackAsync();
        }
        Assert.False(await f.Worker().DispatchOnceAsync(default));
        Assert.Equal(0, f.Http.Calls);
        await using var check = f.Services.CreateAsyncScope();
        Assert.Equal(0, await check.ServiceProvider.GetRequiredService<AppDbContext>().Courses.CountAsync());
    }

    [Fact]
    public async Task Unchanged_tracked_entities_do_not_create_notifications_and_hard_deletes_keep_url()
    {
        await using var f = await Fixture.Create();
        await using var scope = f.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var course = Course.Create("English", "EN");
        db.Add(course); await db.SaveChangesAsync();
        await db.IndexNowOutbox.ExecuteDeleteAsync();
        await db.SaveChangesAsync();
        Assert.Empty(await db.IndexNowOutbox.ToListAsync());
        db.Remove(course); await db.SaveChangesAsync();
        var paths = JsonSerializer.Deserialize<string[]>((await db.IndexNowOutbox.SingleAsync()).PathsJson)!;
        Assert.Contains($"/courses/{course.Id}", paths);
    }

    [Fact]
    public async Task Fresh_worker_reads_persisted_queue_and_sends_exact_payload_with_generated_course_id()
    {
        await using var f = await Fixture.Create();
        int id;
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var course = Course.Create("English", "EN"); db.Add(course); await db.SaveChangesAsync(); id = course.Id;
        }
        // No in-memory channel or producer instance survives into this new worker.
        Assert.True(await f.Worker().DispatchOnceAsync(default));
        using var payload = JsonDocument.Parse(f.Http.Body);
        var root = payload.RootElement;
        Assert.Equal(new[] { "host", "key", "keyLocation", "urlList" }, root.EnumerateObject().Select(x => x.Name).Order().ToArray());
        Assert.Equal("2blanguage.com", root.GetProperty("host").GetString());
        Assert.Equal("tobe-indexnow-test-key", root.GetProperty("key").GetString());
        Assert.Equal("https://2blanguage.com/tobe-indexnow-test-key.txt", root.GetProperty("keyLocation").GetString());
        Assert.Equal(new[] { "https://2blanguage.com", "https://2blanguage.com/courses", $"https://2blanguage.com/courses/{id}", "https://2blanguage.com/schedule", "https://2blanguage.com/teachers" },
            root.GetProperty("urlList").EnumerateArray().Select(x => x.GetString()).Order().ToArray());
        Assert.False(await f.Worker().DispatchOnceAsync(default));
        Assert.Equal(1, f.Http.Calls);
    }

    [Fact]
    public async Task Catalog_creations_and_known_id_updates_never_expand_other_public_detail_pages()
    {
        await using var f = await Fixture.Create();
        await using var scope = f.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var role = Role.Create("Teacher"); db.Add(role); await db.SaveChangesAsync();
        var firstUser = User.Create(null, "synthetic-only-hash", "First", "Teacher", role.Id, "+12025550129");
        var secondUser = User.Create(null, "synthetic-only-hash", "Second", "Teacher", role.Id, "+12025550130");
        db.AddRange(firstUser, secondUser); await db.SaveChangesAsync();
        var firstCourse = Course.Create("Other course", "OTHER");
        var firstTeacher = TeacherProfile.Create(firstUser.Id, "Other teacher", null, null, null, null, default, true);
        db.AddRange(firstCourse, firstTeacher); await db.SaveChangesAsync();
        await db.IndexNowOutbox.ExecuteDeleteAsync();

        var course = Course.Create("Edited course", "EDITED");
        db.Add(course); await db.SaveChangesAsync();
        await f.Worker().DispatchOnceAsync(default);
        AssertOnlyDynamicUrl($"https://2blanguage.com/courses/{course.Id}");
        course.Update("Edited course title", "EDITED", "New description", true);
        await db.SaveChangesAsync(); await f.Worker().DispatchOnceAsync(default);
        AssertOnlyDynamicUrl($"https://2blanguage.com/courses/{course.Id}");

        var teacher = TeacherProfile.Create(secondUser.Id, "Edited teacher", null, null, null, null, default, true);
        db.Add(teacher); await db.SaveChangesAsync(); await f.Worker().DispatchOnceAsync(default);
        AssertOnlyDynamicUrl($"https://2blanguage.com/teachers/{teacher.Id}");
        teacher.Update("Edited teacher title", null, null, null, null, default, true, 0);
        await db.SaveChangesAsync(); await f.Worker().DispatchOnceAsync(default);
        AssertOnlyDynamicUrl($"https://2blanguage.com/teachers/{teacher.Id}");
        Assert.Equal(4, f.Http.Calls);

        void AssertOnlyDynamicUrl(string url)
        {
            using var json = JsonDocument.Parse(f.Http.Body);
            Assert.Equal(new[] { url }, json.RootElement.GetProperty("urlList").EnumerateArray().Select(x => x.GetString())
                .Where(x => x!.StartsWith("https://2blanguage.com/courses/", StringComparison.Ordinal)
                    || x.StartsWith("https://2blanguage.com/teachers/", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public async Task Transient_failure_is_persisted_and_retried_by_new_worker()
    {
        await using var f = await Fixture.Create();
        await f.Enqueue(["/faq", "/faq"]);
        f.Http.Status = HttpStatusCode.TooManyRequests;
        await f.Worker().DispatchOnceAsync(default);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.IndexNowOutbox.SingleAsync();
            Assert.Null(row.CompletedAtUtc); Assert.Null(row.LeaseId); Assert.Equal(1, row.Attempts);
            Assert.True(row.AvailableAtUtc > DateTime.UtcNow);
            row.AvailableAtUtc = DateTime.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
        }
        f.Http.Status = HttpStatusCode.Accepted;
        await f.Worker().DispatchOnceAsync(default);
        Assert.Equal(2, f.Http.Calls);
        using var json = JsonDocument.Parse(f.Http.Body);
        Assert.Single(json.RootElement.GetProperty("urlList").EnumerateArray());
    }

    [Fact]
    public async Task Expired_crash_lease_is_reclaimed_and_rejection_retained_for_operator()
    {
        await using var f = await Fixture.Create();
        await f.Enqueue(["/faq"]);
        await using (var scope = f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.IndexNowOutbox.ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseId, Guid.NewGuid())
                .SetProperty(x => x.AvailableAtUtc, DateTime.UtcNow.AddMinutes(-11)));
        }
        f.Http.Status = HttpStatusCode.Forbidden;
        await f.Worker().DispatchOnceAsync(default);
        await using var check = f.Services.CreateAsyncScope();
        var row = await check.ServiceProvider.GetRequiredService<AppDbContext>().IndexNowOutbox.SingleAsync();
        Assert.NotNull(row.CompletedAtUtc); Assert.Equal("rejected_403", row.ErrorCode);
    }

    [Fact]
    public async Task Disabled_worker_does_not_consume_committed_work()
    {
        await using var f = await Fixture.Create();
        await f.Enqueue(["/faq"]); f.Config["IndexNow:Enabled"] = "false";
        Assert.False(await f.Worker().DispatchOnceAsync(default));
        Assert.Equal(0, f.Http.Calls);
        await using var scope = f.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<AppDbContext>().IndexNowOutbox.SingleAsync();
        Assert.Null(row.CompletedAtUtc);
        Assert.Equal("configuration_invalid", row.ErrorCode);
    }

    [Fact]
    public async Task Committed_duplicate_jobs_are_coalesced_without_suppressing_later_edits()
    {
        await using var f = await Fixture.Create();
        await f.Enqueue(["/faq"]); await f.Enqueue(["/faq"]);
        await f.Worker().DispatchOnceAsync(default);
        Assert.Equal(1, f.Http.Calls);
        Assert.False(await f.Worker().DispatchOnceAsync(default));
        // A genuine later update must not be hidden by an in-memory time-window cache.
        await f.Enqueue(["/faq"]); await f.Worker().DispatchOnceAsync(default);
        Assert.Equal(2, f.Http.Calls);
    }

    [Fact]
    public async Task Article_draft_publish_slug_unpublish_and_soft_delete_capture_exact_old_urls()
    {
        await using var f = await Fixture.Create();
        await using var scope = f.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var role = Role.Create("Staff"); db.Add(role); await db.SaveChangesAsync();
        var author = User.Create(null, "synthetic-only-hash", "Test", "Author", role.Id, "+12025550129");
        db.Add(author); await db.SaveChangesAsync();
        var content = new ArticleContent("Title", "Intro", "Body", "Conclusion", null, null, null,
            "Title", "Intro", "Body", "Conclusion", null, null, null, "first-slug", null, author.Id, false);
        var article = Article.Create(content); db.Add(article); await db.SaveChangesAsync();
        Assert.Empty(await db.IndexNowOutbox.ToListAsync());
        article.Update(content with { IsPublished = true }); await db.SaveChangesAsync();
        Assert.Contains("/articles/first-slug", JsonSerializer.Deserialize<string[]>((await db.IndexNowOutbox.SingleAsync()).PathsJson)!);
        await db.IndexNowOutbox.ExecuteDeleteAsync();
        article.Update(content with { IsPublished = true, Slug = "second-slug" }); await db.SaveChangesAsync();
        var paths = JsonSerializer.Deserialize<string[]>((await db.IndexNowOutbox.SingleAsync()).PathsJson)!;
        Assert.Contains("/articles/first-slug", paths); Assert.Contains("/articles/second-slug", paths);
        await db.IndexNowOutbox.ExecuteDeleteAsync();
        article.Update(content with { IsPublished = false, Slug = "second-slug" }); await db.SaveChangesAsync();
        Assert.Contains("/articles/second-slug", JsonSerializer.Deserialize<string[]>((await db.IndexNowOutbox.SingleAsync()).PathsJson)!);
        await db.IndexNowOutbox.ExecuteDeleteAsync();
        article.Update(content with { IsPublished = true, Slug = "second-slug" }); await db.SaveChangesAsync();
        await db.IndexNowOutbox.ExecuteDeleteAsync();
        article.Retire(); await db.SaveChangesAsync();
        paths = JsonSerializer.Deserialize<string[]>((await db.IndexNowOutbox.SingleAsync()).PathsJson)!;
        Assert.Contains("/articles/second-slug", paths); Assert.DoesNotContain(paths, x => x.Contains("-deleted-"));
    }

    [Fact]
    public async Task Distinct_url_groups_keep_their_own_submission_results_and_paginate_newest_first()
    {
        await using var f = await Fixture.Create();
        await f.Enqueue(["/articles/first"]);
        await f.Enqueue(["/grammar/second"]);
        f.Http.OnSend = () => f.Http.Status = f.Http.Calls == 1 ? HttpStatusCode.Accepted : HttpStatusCode.Forbidden;
        await f.Worker().DispatchOnceAsync(default);
        Assert.Equal(2, f.Http.Calls);
        await using var scope = f.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.IndexNowOutbox.AsNoTracking().ToListAsync();
        Assert.Contains(rows, row => row.LastHttpStatus == 202 && row.ErrorCode is null && row.CompletedAtUtc.HasValue);
        Assert.Contains(rows, row => row.LastHttpStatus == 403 && row.ErrorCode == "rejected_403" && row.CompletedAtUtc.HasValue);
        foreach (var row in rows)
            Assert.Equal(new[] { "https://2blanguage.com" + JsonSerializer.Deserialize<string[]>(row.PathsJson)!.Single() },
                JsonSerializer.Deserialize<string[]>(row.SubmittedUrlsJson!));
        var firstPage = await f.History(db, 1);
        var secondPage = await f.History(db, 2);
        Assert.Equal(2, firstPage.Total);
        Assert.Equal(2, secondPage.Total);
        Assert.NotEqual(firstPage.Items.Single().Id, secondPage.Items.Single().Id);
        Assert.True(firstPage.Items.Single().CreatedAtUtc >= secondPage.Items.Single().CreatedAtUtc);
    }

    [Fact]
    public async Task Legacy_completion_without_http_status_is_not_reported_as_accepted()
    {
        await using var f = await Fixture.Create();
        await f.Enqueue(["/articles/old"]);
        await using var scope = f.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.IndexNowOutbox.ExecuteUpdateAsync(s => s.SetProperty(x => x.CompletedAtUtc, DateTime.UtcNow));
        var page = await f.History(db, 1);
        var row = page.Items.Single();
        Assert.Equal("completion_unknown", row.Status);
        Assert.Null(row.LastHttpStatus);
    }

    [Fact]
    public async Task Article_and_grammar_edits_only_submit_the_changed_public_url()
    {
        await using var f = await Fixture.Create();
        await using var scope = f.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var role = Role.Create("Staff"); db.Add(role); await db.SaveChangesAsync();
        var author = User.Create(null, "synthetic-only-hash", "Test", "Author", role.Id, "+12025550129");
        db.Add(author); await db.SaveChangesAsync();
        var content = new ArticleContent("Title", "Intro", "Body", "Conclusion", null, null, null,
            "Title", "Intro", "Body", "Conclusion", null, null, null, "edited-article", null, author.Id, true);
        var article = Article.Create(content);
        db.AddRange(article, Article.Create(content with { Slug = "other-article" }));
        var lesson = GrammarLesson.Create("Title", "edited-lesson", "Summary", "A1", isPublished: true);
        db.AddRange(lesson, GrammarLesson.Create("Other", "other-lesson", "Summary", "A1", isPublished: true));
        await db.SaveChangesAsync();
        await db.IndexNowOutbox.ExecuteDeleteAsync();
        article.Update(content with { TitleFa = "Edited" });
        var tag = Tag.Create("New tag"); db.Add(tag); article.SetTags([tag]);
        await db.SaveChangesAsync();
        Assert.True(await f.Worker().DispatchOnceAsync(default));
        Assert.Equal(1, f.Http.Calls);
        using (var json = JsonDocument.Parse(f.Http.Body))
            Assert.Equal(new[] { "https://2blanguage.com/articles/edited-article" }, json.RootElement.GetProperty("urlList").EnumerateArray().Select(x => x.GetString()));
        var row = await db.IndexNowOutbox.AsNoTracking().SingleAsync();
        Assert.Equal(202, row.LastHttpStatus);
        Assert.NotNull(row.LastAttemptAtUtc);
        Assert.Equal(new[] { "https://2blanguage.com/articles/edited-article" }, JsonSerializer.Deserialize<string[]>(row.SubmittedUrlsJson!));
        await db.IndexNowOutbox.ExecuteDeleteAsync();
        lesson.Update("Edited", "edited-lesson", "Summary", "A1", null, null, null, true);
        await db.SaveChangesAsync();
        Assert.True(await f.Worker().DispatchOnceAsync(default));
        Assert.Equal(2, f.Http.Calls);
        using (var json = JsonDocument.Parse(f.Http.Body))
            Assert.Equal(new[] { "https://2blanguage.com/grammar/edited-lesson" }, json.RootElement.GetProperty("urlList").EnumerateArray().Select(x => x.GetString()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invalid_message_stays_pending_even_with_valid_neighbour(bool withValid)
    {
        await using var f = await Fixture.Create();
        await f.Enqueue(["/dashboard"]);
        if (withValid) await f.Enqueue(["/grammar"]);
        await f.Worker().DispatchOnceAsync(default);
        await using var scope = f.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().IndexNowOutbox.ToListAsync();
        var invalid = rows.Single(x => x.PathsJson.Contains("dashboard"));
        Assert.Null(invalid.CompletedAtUtc);
        Assert.Null(invalid.LeaseId);
        Assert.Equal("no_valid_urls", invalid.ErrorCode);
        Assert.Equal(withValid ? 1 : 0, f.Http.Calls);
        if (withValid)
        {
            var valid = rows.Single(x => x.Id != invalid.Id);
            Assert.NotNull(valid.CompletedAtUtc);
            Assert.Null(valid.ErrorCode);
        }
    }

    [Fact]
    public async Task Configuration_change_after_first_http_batch_cannot_complete_outbox()
    {
        await using var f = await Fixture.Create();
        await f.Enqueue(Enumerable.Range(1, 101).Select(id => $"/courses/{id}").ToArray());
        f.Http.OnSend = () => f.Config["IndexNow:Enabled"] = "false";
        await f.Worker().DispatchOnceAsync(default);
        Assert.Equal(1, f.Http.Calls);
        await using var scope = f.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<AppDbContext>().IndexNowOutbox.SingleAsync();
        Assert.Null(row.CompletedAtUtc);
        Assert.Null(row.LeaseId);
        Assert.Equal("configuration_invalid", row.ErrorCode);
    }

    [Fact]
    public async Task Empty_paths_do_not_complete_or_send_http()
    {
        await using var f = await Fixture.Create();
        await f.Enqueue([]);
        await f.Worker().DispatchOnceAsync(default);
        Assert.Equal(0, f.Http.Calls);
        await using var scope = f.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<AppDbContext>().IndexNowOutbox.SingleAsync();
        Assert.Null(row.CompletedAtUtc);
        Assert.Equal("no_valid_urls", row.ErrorCode);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string file = Path.Combine(Path.GetTempPath(), $"tobe-indexnow-{Guid.NewGuid():N}.db");
        public ServiceProvider Services { get; private set; } = null!;
        public Handler Http { get; } = new();
        public IConfigurationRoot Config { get; } = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["IndexNow:Enabled"] = "true", ["IndexNow:Key"] = "tobe-indexnow-test-key", ["IndexNow:SiteUrl"] = "https://2blanguage.com"
        }).Build();
        private IndexNowService service = null!;
        public static async Task<Fixture> Create()
        {
            var f = new Fixture();
            var services = new ServiceCollection();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={f.file}").AddInterceptors(new IndexNowSaveChangesInterceptor()));
            f.Services = services.BuildServiceProvider();
            f.service = new IndexNowService(new Factory(f.Http), f.Config, new Environment(), NullLogger<IndexNowService>.Instance);
            await using var scope = f.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync();
            return f;
        }
        public Task<LanguageInstitute.Application.Common.Interfaces.IndexNowHistoryPage> History(AppDbContext db, int page) =>
            new SeoOpsService(db, new Factory(Http), service).IndexNowHistoryAsync(page, 1, default);
        public IndexNowDispatchHostedService Worker() => new(Services.GetRequiredService<IServiceScopeFactory>(), service, NullLogger<IndexNowDispatchHostedService>.Instance);
        public async Task Enqueue(string[] paths)
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.IndexNowOutbox.Add(new() { PathsJson = JsonSerializer.Serialize(paths) }); await db.SaveChangesAsync();
        }
        public async ValueTask DisposeAsync() { await Services.DisposeAsync(); SqliteConnection.ClearAllPools(); File.Delete(file); }
    }
    private sealed class Handler : HttpMessageHandler
    {
        public Action? OnSend { get; set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.Accepted;
        public int Calls { get; private set; }
        public string Body { get; private set; } = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Assert.Equal(HttpMethod.Post, request.Method); Assert.Equal("https://api.indexnow.org/indexnow", request.RequestUri!.AbsoluteUri); Calls++; OnSend?.Invoke(); Body = await request.Content!.ReadAsStringAsync(ct); return new(Status); }
    }
    private sealed class Factory(Handler handler) : IHttpClientFactory { public HttpClient CreateClient(string name) => new(handler, false); }
    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
