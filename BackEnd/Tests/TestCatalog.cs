using System.Net.Http.Headers;
using System.Text.Json;
namespace LanguageInstitute.Tests;
internal static class TestCatalog
{
    public static async Task<int> SeedCourseIdAsync(HttpClient client,string token)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,"/api/Courses");
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
        using var response=await client.SendAsync(request);response.EnsureSuccessStatusCode();
        using var document=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").EnumerateArray().Min(c => c.GetProperty("id").GetInt32());
    }
}
