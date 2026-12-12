using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// Site content managed from the panel: FAQ, the «تماس با ما» inbox, the announcement bar and the site theme.
/// </summary>
public class SiteContentTests : IClassFixture<InstituteApiFactory>
{
    private const string Pw = "ChangeMe!123";
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];
    private readonly HttpClient _client;

    public SiteContentTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    // ───────────────────────────── FAQ ─────────────────────────────

    [Fact]
    public async Task Faq_visitors_see_published_only_and_staff_manage_the_lifecycle()
    {
        var staff = await LoginAsync("staff@institute.local");
        var published = await CreateFaqAsync(staff, "پرسش منتشرشدهٔ آزمون؟", "پاسخ منتشرشده", isActive: true);
        var draft = await CreateFaqAsync(staff, "پرسش پیش‌نویس آزمون؟", "پاسخ پیش‌نویس", isActive: false);

        var anon = await ListFaqIdsAsync(null, "/api/Faqs?pageSize=200&onlyActives=false");
        Assert.Contains(published, anon);
        Assert.DoesNotContain(draft, anon);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/Faqs/{draft}")).StatusCode);

        var forStaff = await ListFaqIdsAsync(staff, "/api/Faqs?pageSize=200");
        Assert.Contains(draft, forStaff);
        var page = await GetOkAsync(staff, "/api/Faqs?newest=true&published=false&page=1&pageSize=1");
        Assert.Equal(draft, page.GetProperty("records")[0].GetProperty("id").GetInt32());
        Assert.Contains(published, page.GetProperty("displayOrderIds").EnumerateArray().Select(value => value.GetInt32()));

        await SendOkAsync(staff, HttpMethod.Put, "/api/Faqs/active", new { id = draft, isActive = true });
        Assert.Contains(draft, await ListFaqIdsAsync(null, "/api/Faqs?pageSize=200"));

        var updated = await SendOkAsync(staff, HttpMethod.Put, "/api/Faqs", new { id = draft, question = "پرسش ویرایش‌شده؟" });
        Assert.Equal("پرسش ویرایش‌شده؟", updated.GetProperty("question").GetString());
        Assert.Equal("پاسخ پیش‌نویس", updated.GetProperty("answer").GetString());

        var reordered = await SendOkAsync(staff, HttpMethod.Put, "/api/Faqs/order", new { ids = new[] { draft, published } });
        var first = reordered.EnumerateArray().First();
        Assert.Equal(draft, first.GetProperty("id").GetInt32());
        Assert.Equal(1, first.GetProperty("displayOrder").GetInt32());

        await SendOkAsync(staff, HttpMethod.Delete, $"/api/Faqs/{draft}");
        Assert.DoesNotContain(draft, await ListFaqIdsAsync(staff, "/api/Faqs?pageSize=200"));
    }

    [Fact]
    public async Task Faq_writes_need_staff_and_valid_text()
    {
        var body = new { question = "؟", answer = "!" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/api/Faqs", body)).StatusCode);

        var student = await LoginAsync("student@institute.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(student, HttpMethod.Post, "/api/Faqs", body)).StatusCode);

        var director = await LoginAsync("director@institute.local");
        var empty = await SendAsync(director, HttpMethod.Post, "/api/Faqs", new { question = " ", answer = "پاسخ" });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var tooLong = await SendAsync(director, HttpMethod.Post, "/api/Faqs", new { question = "پرسش؟", answer = new string('x', 4001) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    // ───────────────────────────── contact requests ─────────────────────────────

    [Fact]
    public async Task Contact_request_is_anonymous_normalized_and_reviewed_by_staff()
    {
        var create = await _client.PostAsJsonAsync("/api/ContactRequests", new
        {
            firstName = "نیما",
            lastName = "آزمونی",
            phoneNumber = "۰۹۱۲ ۷۷۷ ۶۶۵۵",
            email = "Nima@Example.com",
            preferredContactTime = "عصرها",
            message = "کلاس عصر دارید؟"
        });
        var created = await DataAsync(create);
        var id = created.GetProperty("id").GetInt32();
        Assert.True(id > 0);

        var staff = await LoginAsync("staff@institute.local");
        var list = await GetOkAsync(staff, "/api/ContactRequests?isReviewed=false&pageSize=200");
        var row = list.GetProperty("records").EnumerateArray().Single(r => r.GetProperty("id").GetInt32() == id);
        Assert.Equal("09127776655", row.GetProperty("phoneNumber").GetString());
        Assert.Equal("nima@example.com", row.GetProperty("email").GetString());
        Assert.False(row.GetProperty("isReviewed").GetBoolean());
        Assert.True(list.GetProperty("unreviewedCount").GetInt32() >= 1);
        Assert.EndsWith("Z", row.GetProperty("createdAt").GetString());

        var search = await GetOkAsync(staff, "/api/ContactRequests?q=" + Uri.EscapeDataString("۷۷۷۶۶"));
        Assert.Contains(search.GetProperty("records").EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);
        var byName = await GetOkAsync(staff, "/api/ContactRequests?q=" + Uri.EscapeDataString("نیما آزمونی"));
        Assert.Contains(byName.GetProperty("records").EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);

        var reviewed = await SendOkAsync(staff, HttpMethod.Put, "/api/ContactRequests", new { id, isReviewed = true, adminNote = "تماس گرفته شد" });
        Assert.True(reviewed.GetProperty("isReviewed").GetBoolean());
        Assert.Equal("تماس گرفته شد", reviewed.GetProperty("adminNote").GetString());

        var done = await GetOkAsync(staff, "/api/ContactRequests?isReviewed=true&pageSize=200");
        Assert.Contains(done.GetProperty("records").EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);

        await SendOkAsync(staff, HttpMethod.Delete, $"/api/ContactRequests/{id}");
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(staff, HttpMethod.Get, $"/api/ContactRequests/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("+1 (202) 555-0123", "+12025550123")]
    [InlineData("۰۰۳۷۴ ۷۷ ۱۲۳۴۵۶", "+37477123456")]
    public async Task Contact_request_accepts_international_contact_numbers(string input,string canonical)
    {
        var created=await DataAsync(await _client.PostAsJsonAsync("/api/ContactRequests",new {
            firstName="Global",lastName="Fixture",phoneNumber=input }));
        var id=created.GetProperty("id").GetInt32();
        var staff=await LoginAsync("staff@institute.local");
        var row=await GetOkAsync(staff,$"/api/ContactRequests/{id}");
        Assert.Equal(canonical,row.GetProperty("phoneNumber").GetString());
    }

    [Fact]
    public async Task Contact_request_honeypot_validation_and_privacy()
    {
        var staff = await LoginAsync("staff@institute.local");
        var before = (await GetOkAsync(staff, "/api/ContactRequests?pageSize=1")).GetProperty("totalCount").GetInt32();

        var bot = await DataAsync(await _client.PostAsJsonAsync("/api/ContactRequests", new
        {
            firstName = "Bot", lastName = "Bot", phoneNumber = "09120000000", website = "http://spam.example"
        }));
        Assert.Equal(0, bot.GetProperty("id").GetInt32());
        Assert.Equal(before, (await GetOkAsync(staff, "/api/ContactRequests?pageSize=1")).GetProperty("totalCount").GetInt32());

        var badPhone = await _client.PostAsJsonAsync("/api/ContactRequests", new { firstName = "سارا", lastName = "کریمی", phoneNumber = "12345" });
        Assert.Equal(HttpStatusCode.BadRequest, badPhone.StatusCode);
        var badName = await _client.PostAsJsonAsync("/api/ContactRequests", new { firstName = "س", lastName = "کریمی", phoneNumber = "09121112233" });
        Assert.Equal(HttpStatusCode.BadRequest, badName.StatusCode);
        var badEmail = await _client.PostAsJsonAsync("/api/ContactRequests", new { firstName = "سارا", lastName = "کریمی", phoneNumber = "09121112233", email = "not-an-email" });
        Assert.Equal(HttpStatusCode.BadRequest, badEmail.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/ContactRequests")).StatusCode);
        var student = await LoginAsync("student@institute.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(student, HttpMethod.Get, "/api/ContactRequests")).StatusCode);
    }

    // ───────────────────────────── announcement bar ─────────────────────────────

    [Fact]
    public async Task Announcement_current_follows_visibility_schedule_and_order()
    {
        var director = await LoginAsync("director@institute.local");
        var now = DateTime.UtcNow;
        var future = await CreateBarAsync(director, "نوار آینده", order: -300, startsAt: now.AddDays(2));
        var ended = await CreateBarAsync(director, "نوار تمام‌شده", order: -300, startsAt: now.AddDays(-5), endsAt: now.AddDays(-1));
        var hidden = await CreateBarAsync(director, "نوار پنهان", order: -300, isActive: false);
        var live = await CreateBarAsync(director, "نوار جاری", order: -200, startsAt: now.AddHours(-1), endsAt: now.AddDays(1));

        var current = await DataAsync(await _client.GetAsync("/api/AnnouncementBars/current"));
        Assert.Equal(live, current.GetProperty("id").GetInt32());
        Assert.EndsWith("Z", current.GetProperty("startsAt").GetString());

        await SendOkAsync(director, HttpMethod.Put, "/api/AnnouncementBars/active", new { id = live, isActive = false });
        var afterHide = await DataAsync(await _client.GetAsync("/api/AnnouncementBars/current"));
        if (afterHide.ValueKind == JsonValueKind.Object)
            Assert.DoesNotContain(afterHide.GetProperty("id").GetInt32(), new[] { live, future, ended, hidden });

        foreach (var id in new[] { future, ended, hidden, live })
            await SendOkAsync(director, HttpMethod.Delete, $"/api/AnnouncementBars/{id}");
    }

    [Fact]
    public async Task Announcement_background_image_is_checked_stored_and_removed()
    {
        var staff = await LoginAsync("staff@institute.local");

        var fake = await SendFormAsync(staff, HttpMethod.Post, "/api/AnnouncementBars", BarForm("با تصویر جعلی"), ("bar.png", "not a png"u8.ToArray()));
        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);

        var created = await DataAsync(await SendFormAsync(staff, HttpMethod.Post, "/api/AnnouncementBars", BarForm("با تصویر"), ("bar.png", PngBytes)));
        var id = created.GetProperty("id").GetInt32();
        var image = created.GetProperty("backgroundImageUrl").GetString()!;
        Assert.StartsWith("/uploads/site/announcements/", image);
        Assert.EndsWith(".png", image);

        var form = BarForm("بدون تصویر");
        form["id"] = id.ToString();
        form["removeBackgroundImage"] = "true";
        var removed = await DataAsync(await SendFormAsync(staff, HttpMethod.Put, "/api/AnnouncementBars", form));
        Assert.Equal(string.Empty, removed.GetProperty("backgroundImageUrl").GetString());
        Assert.Equal("بدون تصویر", removed.GetProperty("messageFa").GetString());

        await SendOkAsync(staff, HttpMethod.Delete, $"/api/AnnouncementBars/{id}");
    }

    [Fact]
    public async Task Announcement_rejects_unsafe_links_bad_colours_and_bad_windows()
    {
        var staff = await LoginAsync("staff@institute.local");
        foreach (var (key, value) in new[]
                 {
                     ("linkUrl", "javascript:alert(1)"),
                     ("backgroundColor", "red"),
                     ("heightPx", "500"),
                 })
        {
            var form = BarForm("نوار نامعتبر");
            form[key] = value;
            Assert.Equal(HttpStatusCode.BadRequest, (await SendFormAsync(staff, HttpMethod.Post, "/api/AnnouncementBars", form)).StatusCode);
        }

        var window = BarForm("بازهٔ وارونه");
        window["startsAt"] = "2026-12-01T00:00:00Z";
        window["endsAt"] = "2026-11-01T00:00:00Z";
        Assert.Equal(HttpStatusCode.BadRequest, (await SendFormAsync(staff, HttpMethod.Post, "/api/AnnouncementBars", window)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/AnnouncementBars/current")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/AnnouncementBars")).StatusCode);
        var student = await LoginAsync("student@institute.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(student, HttpMethod.Get, "/api/AnnouncementBars")).StatusCode);
    }

    // ───────────────────────────── theme ─────────────────────────────

    [Fact]
    public async Task Theme_switching_keeps_exactly_one_live_theme()
    {
        var director = await LoginAsync("director@institute.local");
        var original = await DataAsync(await _client.GetAsync("/api/ThemeSettings/active"));
        var originalId = original.GetProperty("id").GetInt32();

        var created = await SendOkAsync(director, HttpMethod.Post, "/api/ThemeSettings", Palette("تم آزمون", "#1F6AA5"));
        var id = created.GetProperty("id").GetInt32();
        Assert.False(created.GetProperty("isActive").GetBoolean());
        Assert.Equal("#1f6aa5", created.GetProperty("primaryColor").GetString());

        await SendOkAsync(director, HttpMethod.Put, "/api/ThemeSettings/active", new { id, isActive = true });
        Assert.Equal(id, (await DataAsync(await _client.GetAsync("/api/ThemeSettings/active"))).GetProperty("id").GetInt32());
        var all = await GetOkAsync(director, "/api/ThemeSettings?pageSize=200");
        Assert.Single(all.GetProperty("records").EnumerateArray(), t => t.GetProperty("isActive").GetBoolean());

        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(director, HttpMethod.Delete, $"/api/ThemeSettings/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(director, HttpMethod.Put, "/api/ThemeSettings/active", new { id, isActive = false })).StatusCode);

        await SendOkAsync(director, HttpMethod.Put, "/api/ThemeSettings/active", new { id = originalId, isActive = true });
        await SendOkAsync(director, HttpMethod.Delete, $"/api/ThemeSettings/{id}");
        Assert.Equal(originalId, (await DataAsync(await _client.GetAsync("/api/ThemeSettings/active"))).GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Theme_is_seeded_validated_and_director_only()
    {
        var active = await DataAsync(await _client.GetAsync("/api/ThemeSettings/active"));
        Assert.Matches("^#[0-9a-f]{6}$", active.GetProperty("primaryColor").GetString()!);

        var director = await LoginAsync("director@institute.local");
        var bad = Palette("تم خراب", "teal");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(director, HttpMethod.Post, "/api/ThemeSettings", bad)).StatusCode);

        var staff = await LoginAsync("staff@institute.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(staff, HttpMethod.Post, "/api/ThemeSettings", Palette("تم کارمند", "#123456"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(staff, HttpMethod.Get, "/api/ThemeSettings")).StatusCode);
    }

    // ───────────────────────────── helpers ─────────────────────────────

    private static object Palette(string name, string primary) => new
    {
        name,
        primaryColor = primary,
        secondaryColor = "#0b2340",
        highlightColor = "#3cc0af",
        neutralColor = "#f4f6f6",
        successColor = "#067647",
        errorColor = "#b42318",
        warningColor = "#a04a05",
        infoColor = "#16395f",
        surfaceColor = "#ffffff",
        surfaceMutedColor = "#e8eeef",
        borderColor = "#dae2e4",
        textColor = "#13202c",
        textMutedColor = "#526372",
    };

    private static Dictionary<string, string> BarForm(string message) => new()
    {
        ["messageFa"] = message,
        ["messageEn"] = "Test bar",
        ["linkUrl"] = "/placement-request",
        ["backgroundColor"] = "#0b2340",
        ["textColor"] = "#ffffff",
        ["heightPx"] = "40",
        ["displayOrder"] = "9",
    };

    private async Task<int> CreateBarAsync(string token, string message, int order, DateTime? startsAt = null, DateTime? endsAt = null, bool isActive = true)
    {
        var form = BarForm(message);
        form["displayOrder"] = order.ToString();
        form["isActive"] = isActive ? "true" : "false";
        if (startsAt is { } s) form["startsAt"] = s.ToString("O");
        if (endsAt is { } e) form["endsAt"] = e.ToString("O");
        var data = await DataAsync(await SendFormAsync(token, HttpMethod.Post, "/api/AnnouncementBars", form));
        return data.GetProperty("id").GetInt32();
    }

    private async Task<int> CreateFaqAsync(string token, string question, string answer, bool isActive)
    {
        var data = await SendOkAsync(token, HttpMethod.Post, "/api/Faqs", new { question, answer, isActive });
        return data.GetProperty("id").GetInt32();
    }

    private async Task<List<int>> ListFaqIdsAsync(string? token, string url)
    {
        var data = token is null ? await DataAsync(await _client.GetAsync(url)) : await GetOkAsync(token, url);
        return data.GetProperty("records").EnumerateArray().Select(r => r.GetProperty("id").GetInt32()).ToList();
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

    private async Task<HttpResponseMessage> SendFormAsync(
        string token,
        HttpMethod method,
        string url,
        Dictionary<string, string> fields,
        (string Name, byte[] Bytes)? file = null)
    {
        var content = new MultipartFormDataContent();
        foreach (var (key, value) in fields)
            content.Add(new StringContent(value), key);
        if (file is { } f)
        {
            var part = new ByteArrayContent(f.Bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            content.Add(part, "backgroundImage", f.Name);
        }
        using var req = new HttpRequestMessage(method, url) { Content = content };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private async Task<JsonElement> SendOkAsync(string token, HttpMethod method, string url, object? body = null) =>
        await DataAsync(await SendAsync(token, method, url, body));

    private async Task<JsonElement> GetOkAsync(string token, string url) =>
        await DataAsync(await SendAsync(token, HttpMethod.Get, url));

    private static async Task<JsonElement> DataAsync(HttpResponseMessage res)
    {
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.StatusCode == HttpStatusCode.OK, $"{res.RequestMessage?.Method} {res.RequestMessage?.RequestUri} → {(int)res.StatusCode}: {text}");
        var json = JsonDocument.Parse(text).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), text);
        return json.GetProperty("data").Clone();
    }
}
