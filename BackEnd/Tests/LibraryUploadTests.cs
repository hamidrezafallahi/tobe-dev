using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class LibraryUploadTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public LibraryUploadTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P076_Teacher_can_upload_audio_file_with_string_media_type()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("Sample audio"), "title");
        form.Add(new StringContent("Upload regression test"), "description");
        form.Add(new StringContent("audio"), "mediaType");
        var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes("fake-mp3"));
        bytes.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(bytes, "file", "sample.mp3");

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Library/upload")
        {
            Content = form
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        var data = json.GetProperty("data");
        Assert.Equal("Sample audio", data.GetProperty("title").GetString());
        Assert.Equal(1, data.GetProperty("mediaType").GetInt32());
        Assert.StartsWith("/uploads/library/", data.GetProperty("filePath").GetString());
    }

    [Fact]
    public async Task P076_Teacher_can_upload_file_with_legacy_other_media_type()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("Worksheet"), "title");
        form.Add(new StringContent("other"), "mediaType");
        var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes("plain-text"));
        bytes.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(bytes, "file", "notes.txt");

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Library/upload")
        {
            Content = form
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        var data = json.GetProperty("data");
        Assert.Equal(3, data.GetProperty("mediaType").GetInt32());
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }
}
