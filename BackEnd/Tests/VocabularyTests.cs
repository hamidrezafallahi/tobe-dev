using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// Learning content seeded from Persistence/SeedData on startup, and the public word list built on it.
/// </summary>
public class VocabularyTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public VocabularyTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Seed_files_fill_grammar_drafts_and_the_word_list()
    {
        var words = await GetAsync("/api/Vocabulary?pageSize=1");
        Assert.True(words.GetProperty("totalCount").GetInt32() > 500);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lesson = await db.GrammarLessons.Include(l => l.PracticeQuestions).SingleAsync(l => l.Slug == "present-perfect");
        Assert.False(lesson.IsPublished);
        Assert.Equal(2, lesson.PracticeQuestions.Count);

        // A second start inserts nothing new.
        var counts = (await db.GrammarLessons.CountAsync(), await db.VocabularyWords.CountAsync());
        await DatabaseInitializer.InitializeAsync(_factory.Services);
        Assert.Equal(counts, (await db.GrammarLessons.CountAsync(), await db.VocabularyWords.CountAsync()));
    }

    [Fact]
    public async Task Search_matches_word_or_meaning_and_puts_exact_matches_first()
    {
        var byWord = await GetAsync("/api/Vocabulary?q=BOOK");
        var first = byWord.GetProperty("records").EnumerateArray().First();
        Assert.Equal("book", first.GetProperty("word").GetString());
        Assert.Equal("A1", first.GetProperty("level").GetString());

        var byMeaning = await GetAsync("/api/Vocabulary?q=" + Uri.EscapeDataString("آشپزخانه"));
        Assert.Contains(byMeaning.GetProperty("records").EnumerateArray(), r => r.GetProperty("word").GetString() == "kitchen");
    }

    [Fact]
    public async Task Level_filter_narrows_the_list_and_counts_ignore_it()
    {
        var all = await GetAsync("/api/Vocabulary?pageSize=1");
        var a1 = await GetAsync("/api/Vocabulary?level=a1&pageSize=100");

        Assert.All(a1.GetProperty("records").EnumerateArray(), r => Assert.Equal("A1", r.GetProperty("level").GetString()));
        var a1Count = a1.GetProperty("levelCounts").EnumerateArray()
            .Single(c => c.GetProperty("level").GetString() == "A1").GetProperty("count").GetInt32();
        Assert.Equal(a1Count, a1.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            all.GetProperty("totalCount").GetInt32(),
            a1.GetProperty("levelCounts").EnumerateArray().Sum(c => c.GetProperty("count").GetInt32()));

        var unknownLevel = await GetAsync("/api/Vocabulary?level=Z9&pageSize=1");
        Assert.Equal(all.GetProperty("totalCount").GetInt32(), unknownLevel.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Staff_add_edit_and_delete_words_and_duplicates_are_refused()
    {
        var body = new { word = "Quizzlewort", meaning = "اتفاق خوش", ipa = "/ˌsɛɹənˈdɪpɪti/", example = "", level = "c2" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/api/Vocabulary", body)).StatusCode);
        var student = await LoginAsync("student@institute.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(student, HttpMethod.Post, "/api/Vocabulary", body)).StatusCode);

        var staff = await LoginAsync("staff@institute.local");
        var created = await DataAsync(await SendAsync(staff, HttpMethod.Post, "/api/Vocabulary", body));
        var id = created.GetProperty("id").GetInt32();
        Assert.Equal("C2", created.GetProperty("level").GetString());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("example").ValueKind);

        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(staff, HttpMethod.Post, "/api/Vocabulary", body with { word = " quizzlewort " })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(staff, HttpMethod.Put, $"/api/Vocabulary/{id}", body with { word = "book" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SendAsync(staff, HttpMethod.Post, "/api/Vocabulary", body with { word = "zeitgeist", level = "Z9" })).StatusCode);

        var updated = await DataAsync(await SendAsync(staff, HttpMethod.Put, $"/api/Vocabulary/{id}",
            body with { meaning = "خوش‌شانسی اتفاقی", level = "" }));
        Assert.Equal("خوش‌شانسی اتفاقی", updated.GetProperty("meaning").GetString());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("level").ValueKind);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(staff, HttpMethod.Delete, $"/api/Vocabulary/{id}")).StatusCode);
        var afterDelete = await GetAsync("/api/Vocabulary?q=quizzlewort");
        Assert.Equal(0, afterDelete.GetProperty("totalCount").GetInt32());

        // A deleted word can be added again; without a level it is listed under level=none.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(staff, HttpMethod.Post, "/api/Vocabulary", body with { level = "" })).StatusCode);
        var noLevel = await GetAsync("/api/Vocabulary?level=none&q=quizzlewort");
        Assert.Equal(1, noLevel.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Teachers_add_drafts_that_stay_off_the_public_list_until_staff_publish()
    {
        var teacher = await LoginAsync("teacher@institute.local");
        var staff = await LoginAsync("staff@institute.local");
        var student = await LoginAsync("student@institute.local");
        var text = $"draftword{Guid.NewGuid():N}"[..15];
        var body = new { word = text, meaning = "واژهٔ پیش‌نویس", partOfSpeech = "verb", isPublished = true };

        // A word a teacher adds is a draft even when the request asks to publish it.
        var created = await DataAsync(await SendAsync(teacher, HttpMethod.Post, "/api/Vocabulary", body));
        var id = created.GetProperty("id").GetInt32();
        Assert.False(created.GetProperty("isPublished").GetBoolean());
        Assert.Equal("verb", created.GetProperty("partOfSpeech").GetString());

        Assert.Equal(0, (await GetAsync($"/api/Vocabulary?q={text}")).GetProperty("totalCount").GetInt32());
        var forTeacher = await DataAsync(await SendAsync(teacher, HttpMethod.Get, $"/api/Vocabulary/admin?q={text}"));
        Assert.True(forTeacher.GetProperty("records")[0].GetProperty("canEdit").GetBoolean());
        var drafts = await DataAsync(await SendAsync(staff, HttpMethod.Get, "/api/Vocabulary/admin?drafts=true&pageSize=100"));
        Assert.All(drafts.GetProperty("records").EnumerateArray(), r => Assert.False(r.GetProperty("isPublished").GetBoolean()));
        Assert.Contains(drafts.GetProperty("records").EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(student, HttpMethod.Get, "/api/Vocabulary/admin")).StatusCode);

        // Teachers edit only their own drafts and cannot delete.
        var book = (await DataAsync(await SendAsync(teacher, HttpMethod.Get, "/api/Vocabulary/admin?q=book")))
            .GetProperty("records")[0];
        Assert.False(book.GetProperty("canEdit").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(teacher, HttpMethod.Put, $"/api/Vocabulary/{book.GetProperty("id").GetInt32()}",
            new { word = "book", meaning = "دفتر" })).StatusCode);
        var edited = await DataAsync(await SendAsync(teacher, HttpMethod.Put, $"/api/Vocabulary/{id}", body with { meaning = "معنی تازه" }));
        Assert.Equal("معنی تازه", edited.GetProperty("meaning").GetString());
        Assert.False(edited.GetProperty("isPublished").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(teacher, HttpMethod.Delete, $"/api/Vocabulary/{id}")).StatusCode);

        // Staff publish it; then it is on the public page and no longer the teacher's to edit.
        var published = await DataAsync(await SendAsync(staff, HttpMethod.Put, $"/api/Vocabulary/{id}", body with { meaning = "معنی تازه" }));
        Assert.True(published.GetProperty("isPublished").GetBoolean());
        Assert.Equal(1, (await GetAsync($"/api/Vocabulary?q={text}")).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(teacher, HttpMethod.Put, $"/api/Vocabulary/{id}", body)).StatusCode);
    }


    [Fact]
    public async Task Shared_languages_scope_vocabulary_and_grammar_search_and_survive_edits()
    {
        const string catalog = "/api/ContentLanguages";
        var staff = await LoginAsync("staff@institute.local");
        var teacher = await LoginAsync("teacher@institute.local");
        var denied = await _client.PostAsJsonAsync(catalog, new { name = "French" });
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        var added = await SendAsync(teacher, HttpMethod.Post, catalog, new { name = " French " });
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var french = (await DataAsync(added)).GetProperty("id").GetInt32();
        var location = Assert.IsType<Uri>(added.Headers.Location, exactMatch: false);
        Assert.Equal("French", (await GetAsync(location.ToString())).GetProperty("name").GetString());
        var same = await DataAsync(await SendAsync(staff, HttpMethod.Post, catalog, new { name = "french" }));
        Assert.Equal(french, same.GetProperty("id").GetInt32());
        var italian = (await DataAsync(await SendAsync(teacher, HttpMethod.Post, catalog, new { name = "Italian" })))
            .GetProperty("id").GetInt32();
        Assert.Contains((await GetAsync(catalog)).EnumerateArray(), l => l.GetProperty("id").GetInt32() == 1);

        var body = new { word = "menu", meaning = "فهرست", level = "A1", languageId = french };
        var created = await DataAsync(await SendAsync(staff, HttpMethod.Post, "/api/Vocabulary", body));
        var wordId = created.GetProperty("id").GetInt32();
        Assert.Equal(french, created.GetProperty("languageId").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(staff, HttpMethod.Post, "/api/Vocabulary", body)).StatusCode);
        await DataAsync(await SendAsync(staff, HttpMethod.Post, "/api/Vocabulary", body with { languageId = italian }));
        Assert.Equal(1, (await GetAsync($"/api/Vocabulary?q=menu&level=A1&languageId={french}")).GetProperty("totalCount").GetInt32());

        var edited = await DataAsync(await SendAsync(staff, HttpMethod.Put, $"/api/Vocabulary/{wordId}",
            new { body.word, body.meaning, body.level }));
        Assert.Equal(french, edited.GetProperty("languageId").GetInt32());

        var lesson = new { title = "Les adjectifs", slug = "les-adjectifs", summary = "L’accord", level = "A1", languageId = french, isPublished = true };
        var createdLesson = await DataAsync(await SendAsync(staff, HttpMethod.Post, "/api/Grammar", lesson));
        var lessonId = createdLesson.GetProperty("id").GetInt32();
        Assert.Single((await GetAsync($"/api/Grammar?languageId={french}")).EnumerateArray());
        var updatedLesson = await DataAsync(await SendAsync(staff, HttpMethod.Put, $"/api/Grammar/{lessonId}", lesson with { languageId = italian }));
        Assert.Equal(italian, updatedLesson.GetProperty("languageId").GetInt32());
        Assert.Empty((await GetAsync($"/api/Grammar?languageId={french}")).EnumerateArray());
        Assert.Single((await GetAsync($"/api/Grammar?languageId={italian}")).EnumerateArray());
    }

    private async Task<string> LoginAsync(string email)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password = "ChangeMe!123" });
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

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.GetProperty("data").Clone();
    }

    private async Task<JsonElement> GetAsync(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").Clone();
    }
}
