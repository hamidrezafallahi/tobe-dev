using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>The anonymous «پیشنهادات و انتقادات» box: nothing about the sender is kept, and only the director reads it.</summary>
public class SiteFeedbackTests : IClassFixture<InstituteApiFactory>
{
    private const string Url = "/api/SiteFeedback";
    private const string Pw = "ChangeMe!123";
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public SiteFeedbackTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public void The_table_can_only_hold_the_text_and_the_day()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var columns = db.Model.FindEntityType(typeof(SiteFeedback))!.GetProperties().Select(p => p.Name).OrderBy(n => n);
        Assert.Equal(["Id", "Message", "SubmittedOn"], columns);
    }

    [Fact]
    public async Task A_signed_in_sender_leaves_nothing_behind_and_gets_no_row_id()
    {
        var student = await LoginAsync("student@institute.local");
        var text = "متن آزمون ناشناس " + Guid.NewGuid();

        var sent = await DataAsync(await SendAsync(student, HttpMethod.Post, Url, new { message = "  " + text + "  " }));
        Assert.Equal(0, sent.GetProperty("id").GetInt32());

        var director = await LoginAsync("director@institute.local");
        var row = (await GetPageAsync(director, 1, 200)).GetProperty("records").EnumerateArray()
            .Single(r => r.GetProperty("message").GetString() == text);

        // Exactly these fields, and a day with no time in it.
        Assert.Equal(["id", "message", "submittedOn"], row.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", row.GetProperty("submittedOn").GetString());
    }

    [Fact]
    public void The_day_is_the_day_in_Iran()
    {
        var lateNightInIran = SiteFeedback.Create("متن آزمون", new DateTime(2026, 11, 7, 21, 0, 0, DateTimeKind.Utc));
        Assert.Equal(new DateOnly(2026, 11, 8), lateNightInIran.SubmittedOn);
    }

    [Fact]
    public async Task Honeypot_is_not_saved_and_invalid_text_is_refused()
    {
        var director = await LoginAsync("director@institute.local");
        var before = (await GetPageAsync(director, 1, 1)).GetProperty("totalCount").GetInt32();

        var bot = await DataAsync(await _client.PostAsJsonAsync(Url, new { message = "تبلیغ ربات", website = "http://spam.example" }));
        Assert.Equal(0, bot.GetProperty("id").GetInt32());
        Assert.Equal(before, (await GetPageAsync(director, 1, 1)).GetProperty("totalCount").GetInt32());

        foreach (var message in new[] { null, "   ", "اب", new string('x', SiteFeedback.MessageMaxLength + 1) })
            Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(Url, new { message })).StatusCode);
        Assert.Equal(before, (await GetPageAsync(director, 1, 1)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Only_the_director_can_read()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(Url)).StatusCode);
        foreach (var email in new[] { "student@institute.local", "teacher@institute.local", "staff@institute.local" })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(await LoginAsync(email), HttpMethod.Get, Url)).StatusCode);

        var director = await LoginAsync("director@institute.local");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(director, HttpMethod.Get, Url)).StatusCode);
    }

    [Fact]
    public async Task Pages_run_newest_first_with_every_row_exactly_once()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            for (var i = 0; i < 45; i++)
                db.SiteFeedback.Add(SiteFeedback.Create($"ردیف صفحه‌بندی {i}", DateTime.UtcNow));
            await db.SaveChangesAsync();
        }

        var director = await LoginAsync("director@institute.local");
        const int size = 20;
        var first = await GetPageAsync(director, 1, size);
        var total = first.GetProperty("totalCount").GetInt32();
        var pages = (int)Math.Ceiling(total / (double)size);
        Assert.True(pages >= 3);

        var seen = new List<int>();
        for (var p = 1; p <= pages; p++)
        {
            var page = await GetPageAsync(director, p, size);
            Assert.Equal(p, page.GetProperty("pageNumber").GetInt32());
            Assert.Equal(total, page.GetProperty("totalCount").GetInt32());
            var ids = Ids(page);
            Assert.Equal(p < pages ? size : total - size * (pages - 1), ids.Count);
            seen.AddRange(ids);
        }

        Assert.Equal(total, seen.Distinct().Count());
        Assert.Equal(seen.OrderByDescending(id => id), seen);

        // The newest row lands at the very top of page 1.
        var text = "تازه‌ترین پیام " + Guid.NewGuid();
        await DataAsync(await _client.PostAsJsonAsync(Url, new { message = text }));
        Assert.Equal(text, (await GetPageAsync(director, 1, size)).GetProperty("records")[0].GetProperty("message").GetString());
    }

    [Fact]
    public async Task A_page_past_the_end_returns_the_last_page_and_bad_paging_is_harmless()
    {
        var director = await LoginAsync("director@institute.local");
        await DataAsync(await _client.PostAsJsonAsync(Url, new { message = "ردیف برای صفحهٔ آخر" }));
        var total = (await GetPageAsync(director, 1, 10)).GetProperty("totalCount").GetInt32();
        var lastPage = (int)Math.Ceiling(total / 10.0);

        foreach (var beyond in new[] { lastPage + 1, int.MaxValue })
        {
            var page = await GetPageAsync(director, beyond, 10);
            Assert.Equal(lastPage, page.GetProperty("pageNumber").GetInt32());
            Assert.NotEmpty(Ids(page));
        }

        var zero = await GetOkAsync(director, $"{Url}?page=0&pageSize=0");
        Assert.Equal(1, zero.GetProperty("pageNumber").GetInt32());
        Assert.Equal(20, zero.GetProperty("pageSize").GetInt32());
        Assert.Equal(200, (await GetOkAsync(director, $"{Url}?pageSize=100000")).GetProperty("pageSize").GetInt32());
    }

    private static List<int> Ids(JsonElement page) =>
        page.GetProperty("records").EnumerateArray().Select(r => r.GetProperty("id").GetInt32()).ToList();

    private Task<JsonElement> GetPageAsync(string token, int page, int size) =>
        GetOkAsync(token, $"{Url}?page={page}&pageSize={size}");

    private async Task<string> LoginAsync(string email)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password = Pw });
        return (await DataAsync(res)).GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string url, object? body = null)
    {
        using var req = new HttpRequestMessage(method, url);
        if (body is not null) req.Content = JsonContent.Create(body);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private async Task<JsonElement> GetOkAsync(string token, string url) =>
        await DataAsync(await SendAsync(token, HttpMethod.Get, url));

    private static async Task<JsonElement> DataAsync(HttpResponseMessage res)
    {
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.StatusCode == HttpStatusCode.OK, $"{res.RequestMessage?.RequestUri} → {(int)res.StatusCode}: {text}");
        var json = JsonDocument.Parse(text).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), text);
        return json.GetProperty("data").Clone();
    }
}
