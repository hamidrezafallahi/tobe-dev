using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Application.Features.SiteContent;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>Theme fonts, text sizes and uploaded fonts: domain rules plus the API round trip.</summary>
public class ThemeFontsTests : IClassFixture<InstituteApiFactory>
{
    private const string Pw = "ChangeMe!123";
    private static readonly byte[] Woff2Bytes = [0x77, 0x4F, 0x46, 0x32, 0, 1, 0, 0, 0, 0, 0, 0];
    private readonly HttpClient _client;

    public ThemeFontsTests(InstituteApiFactory factory) => _client = factory.CreateClient();

    // ----- domain -----

    [Fact]
    public void New_theme_keeps_the_current_look()
    {
        var theme = ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null);
        Assert.Equal("vazirmatn", theme.FontFamily);
        Assert.Equal("vazirmatn", theme.HeadingFontFamily);
        Assert.Equal(ThemeTextSizes.Medium, theme.BodyTextSize);
        Assert.Equal(ThemeTextSizes.Medium, theme.HeadingTextSize);
        Assert.Null(theme.BodyTextSizePx);
    }

    [Fact]
    public void Fonts_must_come_from_the_list_and_empty_means_unchanged()
    {
        Assert.Throws<DomainException>(() => ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null, "comic-sans"));
        var theme = ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null, " Amiri ", "lalezar");
        Assert.Equal("amiri", theme.FontFamily);
        theme.Update(null, ThemeSetting.DefaultPalette, 1, fontFamily: "", headingFontFamily: null);
        Assert.Equal("amiri", theme.FontFamily);
        Assert.Equal("lalezar", theme.HeadingFontFamily);
    }

    [Fact]
    public void Custom_text_size_needs_pixels_in_range()
    {
        static ThemeSetting Make(ThemeTypography t) => ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null, typography: t);

        Assert.Throws<DomainException>(() => Make(new("custom", null, null, null)));
        Assert.Throws<DomainException>(() => Make(new("custom", 11, null, null)));
        Assert.Throws<DomainException>(() => Make(new("custom", 25, null, null)));
        Assert.Throws<DomainException>(() => Make(new(null, null, "custom", 19)));
        Assert.Throws<DomainException>(() => Make(new(null, null, "custom", 81)));
        Assert.Throws<DomainException>(() => Make(new("huge", null, null, null)));

        var theme = Make(new("custom", 18, "large", 99));
        Assert.Equal((ThemeTextSizes.Custom, 18), (theme.BodyTextSize, theme.BodyTextSizePx));
        Assert.Equal(ThemeTextSizes.Large, theme.HeadingTextSize);
        Assert.Null(theme.HeadingTextSizePx);
    }

    [Theory]
    [InlineData("custom-7", 7)]
    [InlineData("custom-0", null)]
    [InlineData("custom-x", null)]
    [InlineData("vazirmatn", null)]
    [InlineData(null, null)]
    public void Custom_font_key_parsing(string? key, int? expected) =>
        Assert.Equal(expected, CustomFont.IdFromKey(key));

    [Fact]
    public void Custom_font_keys_need_an_active_uploaded_font()
    {
        Assert.Throws<DomainException>(() => ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null, "custom-5"));
        Assert.Throws<DomainException>(() =>
            ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null, "custom-5", isCustomFont: k => k == "custom-6"));
        var theme = ThemeSetting.Create("x", ThemeSetting.DefaultPalette, null, "custom-5", "custom-6", isCustomFont: _ => true);
        Assert.Equal("custom-5", theme.FontFamily);
        Assert.Equal("custom-6", theme.HeadingFontFamily);
    }

    [Fact]
    public void Custom_font_needs_a_name_and_known_category()
    {
        Assert.Throws<DomainException>(() => CustomFont.Create(" ", " ", "general", 1));
        Assert.Throws<DomainException>(() => CustomFont.Create("نام", null, "script", 1));
        var font = CustomFont.Create(null, "Shabnam", "FORMAL", 1);
        Assert.Equal("Shabnam", font.NameFa);
        Assert.Equal("formal", font.Category);
    }

    [Theory]
    [InlineData("woff2", new byte[] { 0x77, 0x4F, 0x46, 0x32 }, true)]
    [InlineData("woff", new byte[] { 0x77, 0x4F, 0x46, 0x46 }, true)]
    [InlineData("ttf", new byte[] { 0, 1, 0, 0 }, true)]
    [InlineData("otf", new byte[] { 0x4F, 0x54, 0x54, 0x4F }, true)]
    [InlineData("woff2", new byte[] { 0x4F, 0x54, 0x54, 0x4F }, false)]
    [InlineData("ttf", new byte[] { 0x3C, 0x73, 0x76, 0x67 }, false)]
    public void Font_signature_must_match_the_extension(string ext, byte[] head, bool ok) =>
        Assert.Equal(ok, SiteFontRules.SignatureMatches(ext, head));

    // ----- API -----

    [Fact]
    public async Task Director_uploads_a_font_uses_it_in_the_theme_and_it_is_then_protected()
    {
        var director = await LoginAsync("director@institute.local");
        var staff = await LoginAsync("staff@institute.local");

        // Not a font (png bytes named .woff2), a staff user and an anonymous caller are all refused.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await UploadAsync(director, "x.woff2", [0x89, 0x50, 0x4E, 0x47, 0, 0, 0, 0])).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(staff, "x.woff2", Woff2Bytes)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(null, "x.woff2", Woff2Bytes)).StatusCode);

        var font = await DataAsync(await UploadAsync(director, "Shabnam.woff2", Woff2Bytes));
        var id = font.GetProperty("id").GetInt32();
        var key = font.GetProperty("key").GetString()!;
        Assert.Equal($"custom-{id}", key);
        Assert.Matches($@"^/uploads/fonts/{id}/[0-9a-f]{{32}}\.woff2$", font.GetProperty("fileUrl").GetString()!);

        var publicList = await DataAsync(await _client.GetAsync("/api/CustomFonts/public"));
        Assert.Contains(publicList.EnumerateArray(), f => f.GetProperty("id").GetInt32() == id);

        // An unknown key is refused; the uploaded one is accepted.
        var palette = Palette("تم فونت");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SendAsync(director, HttpMethod.Post, "/api/ThemeSettings", palette with { FontFamily = "custom-999999" })).StatusCode);
        var theme = await SendOkAsync(director, HttpMethod.Post, "/api/ThemeSettings",
            palette with { FontFamily = key, BodyTextSize = "custom", BodyTextSizePx = 18 });
        var themeId = theme.GetProperty("id").GetInt32();
        Assert.Equal(key, theme.GetProperty("fontFamily").GetString());
        Assert.Equal("vazirmatn", theme.GetProperty("headingFontFamily").GetString());
        Assert.Equal(18, theme.GetProperty("bodyTextSizePx").GetInt32());

        // While the active theme uses the font it can be neither switched off nor deleted.
        var originalId = (await DataAsync(await _client.GetAsync("/api/ThemeSettings/active"))).GetProperty("id").GetInt32();
        await SendOkAsync(director, HttpMethod.Put, "/api/ThemeSettings/active", new { id = themeId, isActive = true });
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(director, HttpMethod.Delete, $"/api/CustomFonts/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(director, HttpMethod.Put, "/api/CustomFonts/active", new { id, isActive = false })).StatusCode);

        await SendOkAsync(director, HttpMethod.Put, "/api/ThemeSettings/active", new { id = originalId, isActive = true });
        await SendOkAsync(director, HttpMethod.Delete, $"/api/ThemeSettings/{themeId}");
        await SendOkAsync(director, HttpMethod.Delete, $"/api/CustomFonts/{id}");
        var after = await DataAsync(await _client.GetAsync("/api/CustomFonts/public"));
        Assert.DoesNotContain(after.EnumerateArray(), f => f.GetProperty("id").GetInt32() == id);
    }

    // ----- helpers -----

    private sealed record ThemeBody(
        string Name, string PrimaryColor, string SecondaryColor, string HighlightColor, string NeutralColor,
        string SuccessColor, string ErrorColor, string WarningColor, string InfoColor, string SurfaceColor,
        string SurfaceMutedColor, string BorderColor, string TextColor, string TextMutedColor)
    {
        public string? FontFamily { get; init; }
        public string? BodyTextSize { get; init; }
        public int? BodyTextSizePx { get; init; }
    }

    private static ThemeBody Palette(string name) => new(
        name, "#1f6aa5", "#0b2340", "#3cc0af", "#f4f6f6", "#067647", "#b42318", "#a04a05", "#16395f",
        "#ffffff", "#e8eeef", "#dae2e4", "#13202c", "#526372");

    private async Task<HttpResponseMessage> UploadAsync(string? token, string fileName, byte[] bytes)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent("شبنم"), "nameFa" },
            { new StringContent("Shabnam"), "nameEn" },
            { new StringContent("general"), "category" },
        };
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue("font/woff2");
        content.Add(part, "fontFile", fileName);
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/CustomFonts") { Content = content };
        if (token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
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
