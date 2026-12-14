using Api.AgentInterface;
using LanguageInstitute.Application.Capabilities.PublicContent;
using LanguageInstitute.Domain.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using ModelContextProtocol.Client;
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

public sealed class ProgramOnlyApiFactory : InstituteApiFactory
{
    protected override bool UseFinalProgramModel => true;
}

public class ProgramCutoverTests(ProgramOnlyApiFactory factory) : IClassFixture<ProgramOnlyApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Program_only_bootstrap_never_creates_unassigned_demo_class_or_legacy_catalog()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var seeded = await db.CourseClasses.SingleAsync(c => c.Title == "Conversation Club");
        Assert.NotNull(seeded.ProgramId);
        Assert.Null(seeded.CourseId);
        Assert.Equal(20, seeded.PlannedSessionCount);
        Assert.Equal(90, seeded.SessionDurationMinutes);
        Assert.IsType<FinalProgramDbContext>(db);
        Assert.Null(db.Model.FindEntityType(typeof(Course)));
        Assert.Null(db.Model.FindEntityType(typeof(CoursePublicProfile)));
    }

    private async Task<string> LoginAsync()
    {
        using var res = await client.PostAsJsonAsync("/api/Identity/login",
            new { email = "director@institute.local", password = "ChangeMe!123" });
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement
            .GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null)
    {
        using var req = new HttpRequestMessage(method, path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) req.Content = JsonContent.Create(body);
        return await client.SendAsync(req);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage res)
    {
        using (res)
        {
            res.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            return doc.RootElement.GetProperty("data").Clone();
        }
    }

    private static bool MissingOrNull(JsonElement data, string key) =>
        !data.TryGetProperty(key, out var value) || value.ValueKind == JsonValueKind.Null;

    [Fact]
    public async Task Final_model_rejects_legacy_paths_without_changing_existing_classes_or_prices()
    {
        var token = await LoginAsync();
        int programId, termId, classId, lessonId;
        const int courseId = 987654321; // retired external identifier, not a row in the final schema
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tag = Guid.NewGuid().ToString("N")[..8];
            var program = AcademicProgram.Create("Cutover " + tag, tag);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var term = AcademicTerm.Create("Cutover " + tag, tag, today, today.AddDays(40));
            db.AddRange(program, term);
            await db.SaveChangesAsync();
            var cls = CourseClass.CreateForProgram(program, "Program " + tag, "A1", term.Id, 24, 90);
            db.CourseClasses.Add(cls);
            await db.SaveChangesAsync();
            db.FeePlans.Add(FeePlan.ForClass(cls.Id, "Class tuition", 1000000m));
            var lesson = GrammarLesson.Create("Program lesson", "program-" + tag, "Summary", "A1");
            lesson.SetRelatedProgram(program);
            db.GrammarLessons.Add(lesson);
            await db.SaveChangesAsync();
            (programId, termId, classId, lessonId) = (program.Id, term.Id, cls.Id, lesson.Id);
        }

        var attempts = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Post, "/api/Classes", new { title = "Unassigned", level = "A1", termId, capacity = 6 }),
            (HttpMethod.Post, "/api/Classes", new { title = "No plan", level = "A1", termId, programId, capacity = 6 }),
            (HttpMethod.Post, "/api/Courses", new { programId, name = "New legacy", levelCode = "A1" }),
            (HttpMethod.Put, $"/api/Courses/{courseId}", new { name = "Changed", levelCode = "A1", defaultCapacity = 8, defaultDurationMinutes = 90, isActive = true }),
            (HttpMethod.Delete, $"/api/Courses/{courseId}", null),
            (HttpMethod.Post, $"/api/Courses/{courseId}/classes", new { termId }),
            (HttpMethod.Put, "/api/FeePlans", new { courseId, title = "Changed", amount = 5 }),
            (HttpMethod.Put, "/api/Gradebook/weights", new { courseId, attendancePercent = 20, homeworkPercent = 40, quizzesPercent = 40 }),
            (HttpMethod.Put, $"/api/PublicCourses/{courseId}/profile", new { language = "English", isPublished = true }),
            (HttpMethod.Post, "/api/NotificationBroadcasts", new { audience = "Course", targetId = courseId, body = "Retired" }),
            (HttpMethod.Post, "/api/Grammar", new { title = "Legacy link", slug = "blocked-cutover-grammar", summary = "Summary", level = "A1", relatedCourseId = courseId })
        };
        foreach (var attempt in attempts)
        {
            using var denied = await SendAsync(token, attempt.Method, attempt.Path, attempt.Body);
            Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        }

        var historical = await DataAsync(await SendAsync(token, HttpMethod.Get, $"/api/FeePlans/resolve?classId={classId}"));
        Assert.Equal("Class", historical.GetProperty("source").GetString());
        Assert.Equal(1000000m, historical.GetProperty("amount").GetDecimal());
        var legacyClass = await DataAsync(await SendAsync(token, HttpMethod.Get, $"/api/Classes/{classId}"));
        Assert.True(MissingOrNull(legacyClass, "courseId"));
        Assert.Equal(programId, legacyClass.GetProperty("programId").GetInt32());
        var retiredCatalog = await DataAsync(await client.GetAsync("/api/PublicCourses"));
        Assert.Empty(retiredCatalog.EnumerateArray());

        var oldLesson = await DataAsync(await SendAsync(token, HttpMethod.Get, $"/api/Grammar/admin/{lessonId}"));
        var preserved = await DataAsync(await SendAsync(token, HttpMethod.Put, $"/api/Grammar/{lessonId}", new
        {
            title = "Updated historical lesson", slug = oldLesson.GetProperty("slug").GetString(),
            summary = "Updated summary", level = "A1", isPublished = false
        }));
        Assert.True(MissingOrNull(preserved, "relatedCourseId"));
        Assert.Equal(programId, preserved.GetProperty("relatedProgramId").GetInt32());

        var direct = await DataAsync(await SendAsync(token, HttpMethod.Post, "/api/Classes", new
        {
            title = "Program class", level = "A2", termId, programId, capacity = 6,
            plannedSessionCount = 24, sessionDurationMinutes = 90
        }));
        Assert.Equal(programId, direct.GetProperty("programId").GetInt32());
        Assert.True(MissingOrNull(direct, "courseId"));
        var directId = direct.GetProperty("id").GetInt32();
        await DataAsync(await SendAsync(token, HttpMethod.Put, "/api/FeePlans",
            new { programId, title = "Program tuition", amount = 1200000 }));
        var resolved = await DataAsync(await SendAsync(token, HttpMethod.Get, $"/api/FeePlans/resolve?classId={directId}"));
        Assert.Equal("Program", resolved.GetProperty("source").GetString());
        Assert.Equal(1200000m, resolved.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Program_only_rest_writes_are_visible_through_official_mcp_client()
    {
        var token = await LoginAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var program = await DataAsync(await SendAsync(token, HttpMethod.Post, "/api/Programs",
            new { name = "PC06E " + tag, code = tag }));
        var programId = program.GetProperty("id").GetInt32();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var term = await DataAsync(await SendAsync(token, HttpMethod.Post, "/api/Terms",
            new { name = "PC06E " + tag, code = tag, startDate = today, endDate = today.AddDays(40) }));
        int teacher;
        await using (var scope = factory.Services.CreateAsyncScope())
            teacher = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
                .Where(u => u.IsActive && u.Role.Name == "Teacher").Select(u => u.Id).FirstAsync();
        var direct = await DataAsync(await SendAsync(token, HttpMethod.Post, "/api/Classes", new
        {
            title = "PC06E offering " + tag, level = "A1", termId = term.GetProperty("id").GetInt32(),
            programId, teacherUserId = teacher, capacity = 6, plannedSessionCount = 20, sessionDurationMinutes = 90
        }));
        var classId = direct.GetProperty("id").GetInt32();
        await DataAsync(await SendAsync(token, HttpMethod.Put, "/api/FeePlans",
            new { programId, title = "Reviewed tuition", amount = 123456 }));
        await DataAsync(await SendAsync(token, HttpMethod.Put, $"/api/PublicPrograms/{programId}/profile",
            new { language = "English", isPublished = true }));
        var rest = await DataAsync(await client.GetAsync($"/api/PublicPrograms/{programId}"));
        var restClass = Assert.Single(rest.GetProperty("openClasses").EnumerateArray());
        Assert.Equal(classId, restClass.GetProperty("id").GetInt32());

        // Same official MCP SDK and actual registered application handlers as the
        // existing public acceptance suite; this uses the Program-only factory data.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AgentInterface:Enabled"] = "true",
            ["AgentInterface:PublicOrigin"] = "https://localhost/"
        });
        builder.Services.AddScoped<IServiceScope>(_ => factory.Services.CreateScope());
        builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IServiceScope>()
            .ServiceProvider.GetRequiredService<IUnitOfWork>());
        builder.Services.AddMediatR(o =>
        {
            o.TypeEvaluator = type => type == typeof(ListPublishedProgramsHandler) ||
                type == typeof(ListPublishedProgramClassesHandler);
            o.RegisterServicesFromAssemblyContaining<ListPublishedProgramsHandler>();
        });
        Assert.True(AgentInterfaceHosting.AddPublic(builder.Services, builder.Configuration, builder.Environment));
        await using var app = builder.Build();
        AgentInterfaceHosting.UseTransportGuard(app);
        app.UseRateLimiter();
        AgentInterfaceHosting.MapPublic(app);
        await app.StartAsync();
        using var http = app.GetTestClient();
        http.BaseAddress = new Uri("https://localhost/");
        var transport = new HttpClientTransport(new() { Endpoint = new Uri("https://localhost/mcp"), Name = "PC06E" }, http);
        await using var mcp = await McpClient.CreateAsync(transport);
        var tools = await mcp.ListToolsAsync();
        Assert.Contains(tools, t => t.Name == "list_program_classes");
        Assert.All(tools, t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint == true));
        var result = await mcp.CallToolAsync("list_program_classes", new Dictionary<string, object?>
        {
            ["programId"] = programId, ["level"] = "A1"
        });
        Assert.NotEqual(true, result.IsError);
        static JsonElement Property(JsonElement obj, string name) =>
            obj.EnumerateObject().Single(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
        var wire = JsonSerializer.SerializeToElement(result);
        var structured = wire.EnumerateObject().FirstOrDefault(p =>
            string.Equals(p.Name, "structuredContent", StringComparison.OrdinalIgnoreCase)).Value;
        if (structured.ValueKind != JsonValueKind.Object)
        {
            using var json = JsonDocument.Parse(Property(Property(wire, "content")[0], "text").GetString()!);
            structured = json.RootElement.Clone();
        }
        Assert.True(Property(structured, "ok").GetBoolean());
        var offering = Assert.Single(Property(Property(structured, "data"), "records").EnumerateArray());
        Assert.Equal(classId, Property(offering, "id").GetInt32());
        Assert.Equal(restClass.GetProperty("feeAmount").GetDecimal(), Property(offering, "feeAmount").GetDecimal());
        Assert.Equal(123456m, Property(offering, "feeAmount").GetDecimal());
        Assert.Equal($"/programs/{programId}#class-{classId}", Property(offering, "path").GetString());
        Assert.DoesNotContain(offering.EnumerateObject(), p => string.Equals(p.Name, "teacherUserId", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Grammar_program_link_is_explicit_private_until_published_and_safe_to_edit()
    {
        var token = await LoginAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var program = await DataAsync(await SendAsync(token, HttpMethod.Post, "/api/Programs",
            new { name = "Grammar " + tag, code = tag }));
        var programId = program.GetProperty("id").GetInt32();
        var slug = "pc06a-" + tag;
        object Lesson(int? relatedProgramId) => new
        {
            title = "Grammar " + tag, slug, summary = "Summary", level = "A1", isPublished = true,
            relatedProgramId, languageId = ContentLanguage.EnglishId,
            practice = new[] { new { prompt = "Choose one", options = new[] { "Yes", "No" }, correctIndex = 0 } }
        };
        using (var bad = await SendAsync(token, HttpMethod.Post, "/api/Grammar", Lesson(int.MaxValue)))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var created = await DataAsync(await SendAsync(token, HttpMethod.Post, "/api/Grammar", Lesson(programId)));
        var id = created.GetProperty("id").GetInt32();
        Assert.Equal(programId, created.GetProperty("relatedProgramId").GetInt32());
        Assert.Single(created.GetProperty("practice").EnumerateArray());
        Assert.True(MissingOrNull(created, "relatedCourseId"));
        Assert.False(created.GetProperty("relatedProgramIsPublic").GetBoolean());
        var publicDraft = await DataAsync(await client.GetAsync("/api/Grammar/" + slug));
        Assert.True(MissingOrNull(publicDraft, "relatedProgramId"));
        Assert.True(MissingOrNull(publicDraft, "relatedProgramName"));
        await DataAsync(await SendAsync(token, HttpMethod.Put, $"/api/PublicPrograms/{programId}/profile",
            new { language = "English", isPublished = true }));
        var published = await DataAsync(await client.GetAsync("/api/Grammar/" + slug));
        Assert.Equal(programId, published.GetProperty("relatedProgramId").GetInt32());
        Assert.True(published.GetProperty("relatedProgramIsPublic").GetBoolean());
        var edited = await DataAsync(await SendAsync(token, HttpMethod.Put, $"/api/Grammar/{id}", Lesson(null)));
        Assert.Equal(programId, edited.GetProperty("relatedProgramId").GetInt32());
        using (var denied = await SendAsync(token, HttpMethod.Delete, $"/api/Programs/{programId}"))
            Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        var cleared = await DataAsync(await SendAsync(token, HttpMethod.Put, $"/api/Grammar/{id}", Lesson(0)));
        Assert.True(MissingOrNull(cleared, "relatedProgramId"));
    }
}
