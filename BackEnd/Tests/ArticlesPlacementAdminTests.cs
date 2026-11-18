using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>Theme font weights, blog articles and staff-managed placement questions.</summary>
public class ArticlesPlacementAdminTests : IClassFixture<InstituteApiFactory>
{
    private const string Pw = "ChangeMe!123";
    private readonly HttpClient _client;

    public ArticlesPlacementAdminTests(InstituteApiFactory factory) => _client = factory.CreateClient();

    // ----- font weights (domain) -----

    [Fact]
    public void Font_weights_take_ten_levels_null_keeps_and_zero_clears()
    {
        var theme = ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null,
            typography: new ThemeTypography(null, null, null, null, BodyWeight: 300, HeadingWeight: 1000));
        Assert.Equal((300, 1000), (theme.BodyFontWeight, theme.HeadingFontWeight));

        theme.Update(null, ThemeSetting.DefaultPalette, 1, typography: new ThemeTypography(null, null, null, null));
        Assert.Equal((300, 1000), (theme.BodyFontWeight, theme.HeadingFontWeight));

        theme.Update(null, ThemeSetting.DefaultPalette, 1, typography: new ThemeTypography(null, null, null, null, 0, 0));
        Assert.Null(theme.BodyFontWeight);
        Assert.Null(theme.HeadingFontWeight);

        foreach (var bad in new[] { 50, 150, 1100, -100 })
            Assert.Throws<DomainException>(() => ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null,
                typography: new ThemeTypography(null, null, null, null, BodyWeight: bad)));
    }

    // ----- articles -----

    [Theory]
    [InlineData("Present Perfect Tips!", "present-perfect-tips")]
    [InlineData("آموزش  زمان حال‌کامل", "آموزش-زمان-حال-کامل")]
    [InlineData("كلاس زبان", "کلاس-زبان")]
    public void Article_slug_keeps_persian_and_latin_letters(string input, string expected) =>
        Assert.Equal(expected, Article.NormalizeSlug(input));

    [Fact]
    public void Article_thumbnail_must_be_a_site_path_or_https()
    {
        Assert.Throws<DomainException>(() => Make("javascript:alert(1)"));
        Assert.Throws<DomainException>(() => Make("//evil.example/x.png"));
        Assert.Equal("/uploads/a.png", Make("/uploads/a.png").ThumbnailFile);

        static Article Make(string thumb) => Article.Create(Content(thumbnail: thumb));
    }

    [Fact]
    public void Article_needs_persian_title_intro_body_and_an_author_and_limits_seo_fields()
    {
        Assert.Throws<DomainException>(() => Article.Create(Content() with { TitleFa = " " }));
        Assert.Throws<DomainException>(() => Article.Create(Content() with { IntroFa = "" }));
        Assert.Throws<DomainException>(() => Article.Create(Content() with { ContentFa = "" }));
        Assert.Throws<DomainException>(() => Article.Create(Content() with { AuthorId = null }));
        Assert.Throws<DomainException>(() => Article.Create(Content() with { MetaDescriptionFa = new string('x', 161) }));
        Assert.Throws<DomainException>(() => Article.Create(Content() with { ExcerptFa = new string('x', 161) }));

        var a = Article.Create(Content() with { MetaKeywordsFa = "واژه، حفظ ,واژه" });
        Assert.Equal("واژه, حفظ", a.MetaKeywordsFa);
        Assert.Equal("مقدمه", a.GetExcerptFa());
        Assert.Equal(string.Empty, a.TitleEn);
    }

    private static ArticleContent Content(string? thumbnail = null) => new(
        "عنوان", "مقدمه", "## بدنه", null, null, null, null,
        null, null, null, null, null, null, null,
        null, thumbnail, 1, false);

    [Fact]
    public async Task Staff_publish_an_article_and_only_published_ones_are_public()
    {
        var staff = await LoginAsync("staff@institute.local");
        var student = await LoginAsync("student@institute.local");
        var authors = await SendOkAsync(staff, HttpMethod.Get, "/api/Articles/admin/authors");
        var authorId = authors.EnumerateArray().First().GetProperty("id").GetInt32();
        var body = new
        {
            titleFa = "چطور واژه حفظ کنیم",
            introFa = "روش‌های ساده برای به خاطر سپردن واژه‌ها.",
            contentFa = "## مرور فاصله‌دار\n\nهر روز کمی مرور کنید.",
            conclusionFa = "کم ولی هر روز.",
            excerptFa = "",
            metaDescriptionFa = "راهنمای کوتاه حفظ واژه",
            metaKeywordsFa = "حفظ واژه، لغت",
            titleEn = "How to memorise words",
            introEn = "",
            contentEn = "",
            conclusionEn = "",
            excerptEn = "",
            metaDescriptionEn = "",
            metaKeywordsEn = "",
            slug = "",
            thumbnailFile = "",
            authorId,
            tags = new[] { "واژه", "حفظ کردن", "واژه" },
            isPublished = false,
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(student, HttpMethod.Post, "/api/Articles", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/api/Articles", body)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SendAsync(staff, HttpMethod.Post, "/api/Articles", body with { authorId = 999999 })).StatusCode);

        var draft = await SendOkAsync(staff, HttpMethod.Post, "/api/Articles", body);
        var id = draft.GetProperty("id").GetInt32();
        var slug = draft.GetProperty("slug").GetString()!;
        Assert.Equal("چطور-واژه-حفظ-کنیم", slug);
        Assert.Equal(new[] { "واژه", "حفظ کردن" },
            draft.GetProperty("blogTags").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToArray());
        Assert.Equal(authorId, draft.GetProperty("authorId").GetInt32());
        Assert.False(string.IsNullOrEmpty(draft.GetProperty("authorName").GetString()));

        // A draft is invisible to the public.
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/Articles/{Uri.EscapeDataString(slug)}")).StatusCode);
        Assert.DoesNotContain((await DataAsync(await _client.GetAsync("/api/Articles"))).EnumerateArray(),
            a => a.GetProperty("id").GetInt32() == id);

        var published = await SendOkAsync(staff, HttpMethod.Put, $"/api/Articles/{id}",
            body with { isPublished = true, tags = new[] { "واژه" } });
        Assert.True(published.GetProperty("isPublished").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, published.GetProperty("publishedAt").ValueKind);
        Assert.Single(published.GetProperty("blogTags").EnumerateArray());

        var page = await DataAsync(await _client.GetAsync($"/api/Articles/{Uri.EscapeDataString(slug)}"));
        Assert.Contains("مرور فاصله‌دار", page.GetProperty("contentFa").GetString());
        Assert.Equal("راهنمای کوتاه حفظ واژه", page.GetProperty("metaDescriptionFa").GetString());
        Assert.Equal("How to memorise words", page.GetProperty("titleEn").GetString());

        // A second article cannot take the same slug; deleting frees it.
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(staff, HttpMethod.Post, "/api/Articles", body)).StatusCode);
        await SendOkAsync(staff, HttpMethod.Delete, $"/api/Articles/{id}");
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/Articles/{Uri.EscapeDataString(slug)}")).StatusCode);
        var again = await SendOkAsync(staff, HttpMethod.Post, "/api/Articles", body);
        await SendOkAsync(staff, HttpMethod.Delete, $"/api/Articles/{again.GetProperty("id").GetInt32()}");
    }

    // ----- placement admin -----

    [Fact]
    public void Placement_question_needs_one_correct_answer_and_distinct_choices()
    {
        Assert.Throws<DomainException>(() => PlacementQuestion.Validate("q", [("a", false), ("b", false)]));
        Assert.Throws<DomainException>(() => PlacementQuestion.Validate("q", [("a", true), ("b", true)]));
        Assert.Throws<DomainException>(() => PlacementQuestion.Validate("q", [("a", true), ("A", false)]));
        Assert.Throws<DomainException>(() => PlacementQuestion.Validate("q", [("a", true)]));
        PlacementQuestion.Validate("q", [("a", true), ("b", false)]);
    }

    [Fact]
    public async Task Staff_build_a_placement_test_and_students_take_it()
    {
        var staff = await LoginAsync("staff@institute.local");
        var student = await LoginAsync("student@institute.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(student, HttpMethod.Get, "/api/Placement/admin")).StatusCode);

        var test = await SendOkAsync(staff, HttpMethod.Post, "/api/Placement/admin", new { title = "آزمون تازه" });
        var testId = test.GetProperty("id").GetInt32();
        Assert.False(test.GetProperty("isPublished").GetBoolean());

        // Publishing an empty test is refused.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SendAsync(staff, HttpMethod.Put, $"/api/Placement/admin/{testId}", new { title = "آزمون تازه", isPublished = true })).StatusCode);
        // A question without exactly one correct choice is refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(staff, HttpMethod.Post, $"/api/Placement/admin/{testId}/questions",
            Question("x", ("a", false), ("b", false)))).StatusCode);

        await SendOkAsync(staff, HttpMethod.Post, $"/api/Placement/admin/{testId}/questions", Question("She ___ tea.", ("drink", false), ("drinks", true), ("drinking", false)));
        await SendOkAsync(staff, HttpMethod.Post, $"/api/Placement/admin/{testId}/questions", Question("I ___ here since 2019.", ("live", false), ("have lived", true)));
        var detail = await SendOkAsync(staff, HttpMethod.Post, $"/api/Placement/admin/{testId}/questions", Question("If I ___ you…", ("were", true), ("am", false)));
        var qs = detail.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(3, qs.Count);

        // Edit the second question, delete the third, then swap the remaining two.
        var q2 = qs[1].GetProperty("id").GetInt32();
        await SendOkAsync(staff, HttpMethod.Put, $"/api/Placement/admin/questions/{q2}", Question("I ___ here since 2019.", ("lived", false), ("have lived", true), ("am living", false)));
        await SendOkAsync(staff, HttpMethod.Delete, $"/api/Placement/admin/questions/{qs[2].GetProperty("id").GetInt32()}");
        var ordered = await SendOkAsync(staff, HttpMethod.Put, $"/api/Placement/admin/{testId}/order",
            new { questionIds = new[] { q2, qs[0].GetProperty("id").GetInt32() } });
        var after = ordered.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(2, after.Count);
        Assert.Equal(q2, after[0].GetProperty("id").GetInt32());
        Assert.Equal(3, after[0].GetProperty("choices").GetArrayLength());

        await SendOkAsync(staff, HttpMethod.Put, $"/api/Placement/admin/{testId}", new { title = "آزمون تازه", isPublished = true });

        // The student sees the two questions (no correct flags) and is scored on them.
        var forStudent = await SendOkAsync(student, HttpMethod.Get, $"/api/Placement/{testId}");
        var studentQs = forStudent.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(2, studentQs.Count);
        Assert.DoesNotContain("isCorrect", forStudent.ToString());
        var answers = studentQs.Select(q => new
        {
            questionId = q.GetProperty("id").GetInt32(),
            choiceId = q.GetProperty("choices")[1].GetProperty("id").GetInt32(), // the correct one in both
        }).ToArray();
        var attempt = await SendOkAsync(student, HttpMethod.Post, $"/api/Placement/{testId}/attempts", new { answers });
        Assert.Equal(2, attempt.GetProperty("rawScore").GetInt32());

        var list = await SendOkAsync(staff, HttpMethod.Get, "/api/Placement/admin");
        var row = list.EnumerateArray().Single(r => r.GetProperty("id").GetInt32() == testId);
        Assert.Equal(1, row.GetProperty("attemptCount").GetInt32());

        await SendOkAsync(staff, HttpMethod.Delete, $"/api/Placement/admin/{testId}");
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(student, HttpMethod.Get, $"/api/Placement/{testId}")).StatusCode);
    }

    // ----- helpers -----

    private static object Question(string prompt, params (string Text, bool IsCorrect)[] choices) =>
        new { prompt, choices = choices.Select(c => new { text = c.Text, isCorrect = c.IsCorrect }).ToArray() };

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

    private async Task<JsonElement> SendOkAsync(string token, HttpMethod method, string url, object? body = null) =>
        await DataAsync(await SendAsync(token, method, url, body));

    private static async Task<JsonElement> DataAsync(HttpResponseMessage res)
    {
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.StatusCode == HttpStatusCode.OK, $"{res.RequestMessage?.Method} {res.RequestMessage?.RequestUri} -> {(int)res.StatusCode}: {text}");
        var json = JsonDocument.Parse(text).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), text);
        return json.GetProperty("data").Clone();
    }
}
