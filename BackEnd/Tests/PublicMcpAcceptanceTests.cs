using Api.AgentInterface;
using LanguageInstitute.Application.Capabilities.PublicContent;
using LanguageInstitute.Application.Features.Articles;
using LanguageInstitute.Application.Features.ContentLanguages;
using LanguageInstitute.Application.Features.Vocabulary;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

// Real production MediatR queries/repositories and disposable SQLite via the existing factory.
// The MCP host is isolated from background jobs, real credentials, production and public traffic.
public sealed class PublicMcpAcceptanceTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    public PublicMcpAcceptanceTests(InstituteApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Default_application_has_no_mcp_endpoint_and_rest_still_works()
    {
        using var http = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("/mcp", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("/mcp/service", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/ContentLanguages/1")).StatusCode);
    }

    [Fact]
    public void Production_opt_in_alone_does_not_enable_mcp_and_invalid_origin_is_denied()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AgentInterface:ProductionEnabled"] = "true"
        }).Build();
        Assert.False(AgentInterfaceHosting.AddPublic(services, config, builder.Environment));
        Assert.Empty(services);
        config["AgentInterface:Enabled"] = "true";
        foreach (var origin in new[] { "http://localhost/", "https://localhost/path", "https://user@localhost/", "https://localhost/?q=1" })
        {
            config["AgentInterface:PublicOrigin"] = origin;
            Assert.Throws<InvalidOperationException>(() => AgentInterfaceHosting.AddPublic(services, config, builder.Environment));
            Assert.Empty(services);
        }
    }

    [Fact]
    public async Task Official_client_reads_public_tools_through_real_handlers_and_hides_nonpublic_rows()
    {
        // Start the existing test-only application, seed synthetic rows in its private database.
        using var rest = _factory.CreateClient();
        var marker = "mcpfixture" + Guid.NewGuid().ToString("N");
        var slug = marker + "-published";
        var body = new string('a', 3999) + "🙂" + "پایان";
        int languageId;
        int articleId;
        int draftId;
        int deletedWordId;
        int teacherProfileId;
        int hiddenProfileId;
        int programId, hiddenProgramId, publicClassId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var authorId = await db.Users.Select(u => u.Id).FirstAsync();
            var teacherRoleId = await db.Users.Where(u => u.Role.Name == "Teacher").Select(u => u.RoleId).FirstAsync();
            var teacherUser = User.Create(null, "synthetic-hash", marker, "Teacher", teacherRoleId,
                phone: "+12025550123", username: marker + "-teacher", isForeignNational: true);
            var hiddenUser = User.Create(null, "synthetic-hash", marker, "Hidden", teacherRoleId,
                phone: "+12025550123", username: marker + "-hidden", isForeignNational: true);
            db.Users.AddRange(teacherUser, hiddenUser);
            await db.SaveChangesAsync();
            var teacherProfile = TeacherProfile.Create(teacherUser.Id, "Public teacher", "Published biography", null, null, 5,
                TeachingModes.Online, true);
            teacherProfile.ReplaceLanguages([(marker, new[] { "A1" })]);
            var hiddenProfile = TeacherProfile.Create(hiddenUser.Id, "Private teacher", "Hidden biography", null, null, 3,
                TeachingModes.Online, false);
            db.TeacherProfiles.AddRange(teacherProfile, hiddenProfile);
            var faq = Faq.Create(marker + " public FAQ", "Public answer", 1, null);
            var hiddenFaq = Faq.Create(marker + " hidden FAQ", "Private answer", 2, null);
            hiddenFaq.SetActive(false);
            db.Faqs.AddRange(faq, hiddenFaq);
            var publicItem = LibraryItem.Create(marker + " public resource", MediaType.Pdf, "/private/never-return.pdf", "application/pdf", authorId, "Public resource");
            publicItem.SetVisibility(true, "A1");
            var hiddenItem = LibraryItem.Create(marker + " hidden resource", MediaType.Pdf, "/private/hidden.pdf", "application/pdf", authorId);
            db.LibraryItems.AddRange(publicItem, hiddenItem);
            var now = DateTime.UtcNow;
            db.AnnouncementBars.AddRange(
                AnnouncementBar.Create("Current MCP notice", "Current MCP notice", null, null, null, null, now.AddMinutes(-5), now.AddHours(1), int.MinValue, null),
                AnnouncementBar.Create("Future MCP notice", "Future MCP notice", null, null, null, null, now.AddDays(1), null, int.MinValue, null));
            await db.SaveChangesAsync();
            teacherProfileId = teacherProfile.Id;
            hiddenProfileId = hiddenProfile.Id;
            var program = AcademicProgram.Create(marker + " program", marker[..20], "private internal program text");
            var hiddenProgram = AcademicProgram.Create(marker + " hidden program", marker[..20] + "H");
            program.UpdatePublicProfile(marker, "Public summary", null, null, null, null, true, 0);
            db.AcademicPrograms.AddRange(program, hiddenProgram);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var term = AcademicTerm.Create(marker, marker[..20], today, today.AddDays(40));
            db.AcademicTerms.Add(term);
            await db.SaveChangesAsync();
            programId = program.Id; hiddenProgramId = hiddenProgram.Id;
            var publicClass = CourseClass.Create(marker + " class", "A1", term.Id, teacherUser.Id, 8,
                programId: program.Id, plannedSessionCount: 16, sessionDurationMinutes: 60);
            var privateClass = CourseClass.Create(marker + " private class", "A1", term.Id, teacherUser.Id, 1,
                format: ClassFormat.Private, programId: program.Id, plannedSessionCount: 16, sessionDurationMinutes: 60);
            db.CourseClasses.AddRange(publicClass, privateClass);
            await db.SaveChangesAsync();
            publicClassId = publicClass.Id;
            db.FeePlans.Add(FeePlan.ForProgram(program.Id, "Public tuition", 123456m));
            await db.SaveChangesAsync();
            var seededLanguage = ContentLanguage.Create(marker);
            db.ContentLanguages.Add(seededLanguage);
            await db.SaveChangesAsync();
            languageId = seededLanguage.Id;
            Article MakeArticle(string suffix, string text, bool published) => Article.Create(new ArticleContent(
                "عنوان", "مقدمه", text, "نتیجه", null, "توضیحات", null,
                "English title", "English intro", "English body", null, null, null, null,
                marker + suffix, null, authorId, published));
            var article = MakeArticle("-published", body, true);
            var draft = MakeArticle("-draft", "private-article-fixture", false);
            var deleted = MakeArticle("-deleted", "deleted-article-fixture", true);
            var secondArticle = MakeArticle("-second", "second-public-article", true);
            db.Articles.AddRange(article, draft, deleted, secondArticle);
            var publicLesson = GrammarLesson.Create(marker + " public", marker + "-grammar", "public summary", "A1",
                contentMd: body, pdfPath: "/private/never-return.pdf", isPublished: true, languageId: languageId);
            var secondLesson = GrammarLesson.Create(marker + " second", marker + "-grammar-second", "another summary", "A1",
                contentHtml: "<p>Public HTML</p>", isPublished: true, languageId: languageId);
            var draftLesson = GrammarLesson.Create(marker + " draft", marker + "-grammar-draft", "private-grammar-fixture", "A1",
                isPublished: false, languageId: languageId);
            var deletedLesson = GrammarLesson.Create(marker + " deleted", marker + "-grammar-deleted", "deleted-grammar-fixture", "A1",
                isPublished: true, languageId: languageId);
            var otherLesson = GrammarLesson.Create(marker + " other", marker + "-grammar-other", "other level", "B2",
                isPublished: true, languageId: languageId);
            db.GrammarLessons.AddRange(publicLesson, secondLesson, draftLesson, deletedLesson, otherLesson);
            var publicWord = VocabularyWord.Create(marker + "-word", "public-word-fixture", null, null, "A1", languageId: languageId);
            var draftWord = VocabularyWord.Create(marker + "-draft", "private-word-fixture", null, null, "A1",
                isPublished: false, languageId: languageId);
            var deletedWord = VocabularyWord.Create(marker + "-deleted", "deleted-word-fixture", null, null, "A1", languageId: languageId);
            var otherLevel = VocabularyWord.Create(marker + "-other", "other-level-fixture", null, null, "B2", languageId: languageId);
            db.VocabularyWords.AddRange(publicWord, draftWord, deletedWord, otherLevel);
            await db.SaveChangesAsync();
            articleId = article.Id;
            draftId = draft.Id;
            deletedWordId = deletedWord.Id;
            deleted.Retire();
            deletedWord.Delete();
            deletedLesson.Delete();
            await db.SaveChangesAsync();
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AgentInterface:Enabled"] = "true",
            ["AgentInterface:PlacementEnrollmentEnabled"] = "true",
            ["AgentInterface:PublicOrigin"] = "https://localhost/"
        });
        // Use the real factory's scoped repository registration, not a fake ISender or fake query.
        builder.Services.AddScoped<IServiceScope>(_ => _factory.Services.CreateScope());
        builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IServiceScope>()
            .ServiceProvider.GetRequiredService<IUnitOfWork>());
        builder.Services.AddMediatR(o =>
        {
            o.TypeEvaluator = type => type == typeof(GetArticleBySlugQueryHandler) ||
                type == typeof(GetVocabularyWordsQueryHandler) || type == typeof(GetContentLanguageQueryHandler) ||
                type == typeof(SearchPublicArticlesHandler) || type == typeof(ListPublicGrammarHandler) ||
                type == typeof(GetPublicGrammarHandler) || type == typeof(ListPublicContentLanguagesHandler) ||
                type == typeof(ListPublicFaqsHandler) || type == typeof(GetCurrentPublicAnnouncementHandler) ||
                type == typeof(ListPublicTeacherProfilesHandler) || type == typeof(GetPublicTeacherProfileHandler) ||
                type == typeof(ListPublicLibraryHandler) || type == typeof(ListPublishedProgramsHandler) ||
                type == typeof(ListPublishedProgramClassesHandler);
            o.RegisterServicesFromAssemblyContaining<GetArticleBySlugQueryHandler>();
        });
        Assert.True(AgentInterfaceHosting.AddPublic(builder.Services, builder.Configuration, builder.Environment));
        await using var app = builder.Build();
        AgentInterfaceHosting.UseTransportGuard(app);
        app.UseRateLimiter();
        AgentInterfaceHosting.MapPublic(app);
        await app.StartAsync();
        using var http = app.GetTestClient();
        http.BaseAddress = new Uri("https://localhost/");

        using var bearer = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        bearer.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "synthetic-not-a-token");
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(bearer)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync("https://localhost:444/mcp", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("/mcp/user", null)).StatusCode);

        var transport = new HttpClientTransport(new() { Endpoint = new Uri("https://localhost/mcp"), Name = "Tobe-acceptance" }, http);
        await using var client = await McpClient.CreateAsync(transport);
        var tools = await client.ListToolsAsync();
        Assert.Equal(new[] { "get_article", "get_content_language", "get_current_announcement", "get_grammar_lesson", "get_placement_request_handoff", "get_teacher", "list_content_languages", "list_faqs", "list_grammar_lessons", "list_program_classes", "list_programs", "list_public_library", "list_teachers", "preview_enrollment", "search_articles", "search_vocabulary" }, tools.Select(t => t.Name).Order().ToArray());
        Assert.All(tools, t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint == true));

        async Task<JsonElement> Call(string name, Dictionary<string, object?> args)
        {
            var result = await client.CallToolAsync(name, args);
            Assert.NotEqual(true, result.IsError);
            var wire = JsonSerializer.SerializeToElement(result);
            if (TryProperty(wire, "structuredContent", out var structured) && structured.ValueKind == JsonValueKind.Object)
                return structured.Clone();
            var text = Property(Property(wire, "content")[0], "text").GetString();
            using var doc = JsonDocument.Parse(text!);
            return doc.RootElement.Clone();
        }
        async Task<JsonElement> ArticleAt(string articleSlug, string locale = "fa", int offset = 0) =>
            await Call("get_article", new() { ["slug"] = articleSlug, ["locale"] = locale, ["offset"] = offset });

        var handoff = Data(await Call("get_placement_request_handoff", new()));
        Assert.Equal("https://localhost/placement-request", Property(handoff, "url").GetString());
        var preview = Data(await Call("preview_enrollment", new() { ["programId"] = programId, ["classId"] = publicClassId }));
        Assert.Equal(publicClassId, Property(Property(preview, "offering"), "id").GetInt32());
        Assert.Equal(123456m, Property(Property(preview, "offering"), "feeAmount").GetDecimal());
        Assert.False(Property(preview, "seatReserved").GetBoolean());
        Assert.False(Property(preview, "paymentCreated").GetBoolean());
        Assert.Equal($"https://localhost/placement-request?classId={publicClassId}", Property(preview, "requestUrl").GetString());
        Assert.Equal("not_found", Error(await Call("preview_enrollment", new() { ["programId"] = hiddenProgramId, ["classId"] = publicClassId })));
        Assert.Equal("not_found", Error(await Call("preview_enrollment", new() { ["programId"] = programId, ["classId"] = int.MaxValue })));
        Assert.Equal("invalid", Error(await Call("preview_enrollment", new() { ["programId"] = programId, ["classId"] = 0 })));

        var first = Data(await ArticleAt(slug));
        Assert.Equal(body[..3999], Property(first, "body").GetString());
        var next = Property(first, "nextOffset").GetInt32();
        Assert.Equal(3999, next);
        var last = Data(await ArticleAt(slug, offset: next));
        Assert.Equal(body, Property(first, "body").GetString() + Property(last, "body").GetString());
        Assert.True(!TryProperty(last, "nextOffset", out var end) || end.ValueKind == JsonValueKind.Null);
        Assert.Equal("English body", Property(Data(await ArticleAt(slug, "en")), "body").GetString());
        Assert.Equal("invalid", Error(await ArticleAt(slug, offset: 4000)));
        Assert.Equal("invalid", Error(await ArticleAt(slug, offset: body.Length + 1)));
        Assert.Equal("invalid", Error(await ArticleAt("../admin")));
        Assert.Equal("not_found", Error(await ArticleAt(marker + "-draft")));
        Assert.Equal("not_found", Error(await ArticleAt(marker + "-deleted")));
        Assert.Equal("not_found", Error(await ArticleAt(marker + "-missing")));
        Assert.False(TryProperty(first, "authorId", out _));
        Assert.False(TryProperty(first, "thumbnailFile", out _));

        var language = Data(await Call("get_content_language", new() { ["languageId"] = languageId }));
        Assert.Equal(marker, Property(language, "name").GetString());
        Assert.Equal("not_found", Error(await Call("get_content_language", new() { ["languageId"] = int.MaxValue })));
        Assert.Equal("invalid", Error(await Call("get_content_language", new() { ["languageId"] = 0 })));

        var vocabArgs = new Dictionary<string, object?> { ["query"] = marker, ["languageId"] = languageId, ["level"] = "A1", ["limit"] = 1 };
        var vocabulary = Data(await Call("search_vocabulary", vocabArgs));
        Assert.Equal(1, Property(vocabulary, "totalCount").GetInt32());
        var records = Property(vocabulary, "records");
        Assert.Equal(1, records.GetArrayLength());
        Assert.Equal(marker + "-word", Property(records[0], "word").GetString());
        Assert.False(TryProperty(records[0], "canEdit", out _));
        vocabArgs["page"] = 2;
        Assert.Equal(0, Property(Data(await Call("search_vocabulary", vocabArgs)), "records").GetArrayLength());
        Assert.Equal("invalid", Error(await Call("search_vocabulary", new() { ["level"] = "Z9" })));

        // New public discovery: DB cursor pages, locale and filters, no full body or private fields in list results.
        var articleArgs = new Dictionary<string, object?> { ["query"] = marker, ["limit"] = 1, ["locale"] = "en" };
        var articlesPage = Data(await Call("search_articles", articleArgs));
        var articleRows = Property(articlesPage, "records");
        Assert.Equal(1, articleRows.GetArrayLength());
        Assert.Equal(slug, Property(articleRows[0], "slug").GetString());
        Assert.Equal("English title", Property(articleRows[0], "title").GetString());
        Assert.False(TryProperty(articleRows[0], "body", out _));
        Assert.False(TryProperty(articleRows[0], "authorId", out _));
        articleArgs["afterId"] = Property(articlesPage, "nextAfterId").GetInt32();
        var articlePageTwo = Data(await Call("search_articles", articleArgs));
        Assert.Equal(marker + "-second", Property(Property(articlePageTwo, "records")[0], "slug").GetString());
        Assert.True(!TryProperty(articlePageTwo, "nextAfterId", out var articleEnd) || articleEnd.ValueKind == JsonValueKind.Null);
        Assert.Equal("invalid", Error(await Call("search_articles", new() { ["limit"] = 21 })));
        Assert.Equal("invalid", Error(await Call("search_articles", new() { ["locale"] = "de" })));

        var grammarArgs = new Dictionary<string, object?> { ["query"] = marker, ["languageId"] = languageId, ["level"] = "a1", ["limit"] = 1 };
        var grammarPage = Data(await Call("list_grammar_lessons", grammarArgs));
        var grammarRows = Property(grammarPage, "records");
        Assert.Equal(1, grammarRows.GetArrayLength());
        Assert.Equal(marker + "-grammar", Property(grammarRows[0], "slug").GetString());
        Assert.False(TryProperty(grammarRows[0], "body", out _));
        Assert.False(TryProperty(grammarRows[0], "pdfPath", out _));
        grammarArgs["afterId"] = Property(grammarPage, "nextAfterId").GetInt32();
        var grammarPageTwo = Data(await Call("list_grammar_lessons", grammarArgs));
        Assert.Equal(marker + "-grammar-second", Property(Property(grammarPageTwo, "records")[0], "slug").GetString());
        Assert.True(!TryProperty(grammarPageTwo, "nextAfterId", out var grammarEnd) || grammarEnd.ValueKind == JsonValueKind.Null);

        async Task<JsonElement> GrammarAt(string lessonSlug, int offset = 0) =>
            await Call("get_grammar_lesson", new() { ["slug"] = lessonSlug, ["offset"] = offset });
        var grammarFirst = Data(await GrammarAt(marker + "-grammar"));
        Assert.Equal("markdown", Property(grammarFirst, "format").GetString());
        Assert.Equal(body[..3999], Property(grammarFirst, "body").GetString());
        var grammarNext = Property(grammarFirst, "nextOffset").GetInt32();
        Assert.Equal(3999, grammarNext);
        var grammarLast = Data(await GrammarAt(marker + "-grammar", grammarNext));
        Assert.Equal(body, Property(grammarFirst, "body").GetString() + Property(grammarLast, "body").GetString());
        Assert.False(TryProperty(grammarFirst, "pdfPath", out _));
        Assert.False(TryProperty(grammarFirst, "practiceQuestions", out _));
        Assert.Equal("html", Property(Data(await GrammarAt(marker + "-grammar-second")), "format").GetString());
        Assert.Equal("not_found", Error(await GrammarAt(marker + "-grammar-draft")));
        Assert.Equal("not_found", Error(await GrammarAt(marker + "-grammar-deleted")));
        Assert.Equal("invalid", Error(await GrammarAt("../admin")));
        Assert.Equal("invalid", Error(await GrammarAt(marker + "-grammar", 4000)));
        Assert.Equal("invalid", Error(await Call("list_grammar_lessons", new() { ["languageId"] = 0 })));

        var languagesPage = Data(await Call("list_content_languages", new() { ["afterId"] = languageId - 1, ["limit"] = 1 }));
        Assert.Equal(languageId, Property(Property(languagesPage, "records")[0], "id").GetInt32());
        Assert.Equal("invalid", Error(await Call("list_content_languages", new() { ["afterId"] = -1 })));

        var faqPage = Data(await Call("list_faqs", new() { ["query"] = marker }));
        var faqRows = Property(faqPage, "records");
        Assert.Equal(1, faqRows.GetArrayLength());
        Assert.Equal("Public answer", Property(faqRows[0], "answer").GetString());
        var notice = Data(await Call("get_current_announcement", new()));
        Assert.Equal("Current MCP notice", Property(notice, "messageEn").GetString());
        var teacherPage = Data(await Call("list_teachers", new() { ["language"] = marker }));
        Assert.Equal(1, Property(teacherPage, "records").GetArrayLength());
        Assert.Equal(teacherProfileId, Property(Property(teacherPage, "records")[0], "id").GetInt32());
        var teacherDetail = Data(await Call("get_teacher", new() { ["profileId"] = teacherProfileId }));
        Assert.Equal("Published biography", Property(teacherDetail, "bio").GetString());
        Assert.Equal(marker, Property(Property(teacherDetail, "languages")[0], "language").GetString());
        Assert.False(TryProperty(teacherDetail, "email", out _));
        Assert.False(TryProperty(teacherDetail, "userId", out _));
        Assert.False(TryProperty(teacherDetail, "username", out _));
        Assert.False(TryProperty(teacherDetail, "isForeignNational", out _));
        Assert.Equal("not_found", Error(await Call("get_teacher", new() { ["profileId"] = hiddenProfileId })));
        var programPage = Data(await Call("list_programs", new() { ["language"] = marker }));
        var programRows = Property(programPage, "records");
        Assert.Equal(1, programRows.GetArrayLength());
        Assert.Equal(programId, Property(programRows[0], "id").GetInt32());
        Assert.Equal($"/programs/{programId}", Property(programRows[0], "path").GetString());
        Assert.DoesNotContain("private internal program text", programRows.GetRawText());
        var offeringPage = Data(await Call("list_program_classes", new() { ["programId"] = programId, ["level"] = "A1" }));
        var offerings = Property(offeringPage, "records");
        Assert.Equal(1, offerings.GetArrayLength());
        Assert.Equal(publicClassId, Property(offerings[0], "id").GetInt32());
        Assert.Equal(123456m, Property(offerings[0], "feeAmount").GetDecimal());
        Assert.Equal($"/programs/{programId}#class-{publicClassId}", Property(offerings[0], "path").GetString());
        Assert.False(TryProperty(offerings[0], "teacherUserId", out _));
        Assert.Equal("not_found", Error(await Call("list_program_classes", new() { ["programId"] = hiddenProgramId })));
        Assert.Equal("invalid", Error(await Call("list_programs", new() { ["limit"] = 21 })));
        var libraryPage = Data(await Call("list_public_library", new() { ["query"] = marker }));
        var libraryRows = Property(libraryPage, "records");
        Assert.Equal(1, libraryRows.GetArrayLength());
        Assert.Equal(marker + " public resource", Property(libraryRows[0], "title").GetString());
        Assert.False(TryProperty(libraryRows[0], "filePath", out _));
        Assert.False(TryProperty(libraryRows[0], "uploadedByUserId", out _));
        Assert.Equal("invalid", Error(await Call("list_public_library", new() { ["limit"] = 21 })));

        // Compare with the existing REST handler and verify no read operation changed publication state.
        using var restResult = await rest.GetAsync("/api/Articles/" + slug);
        Assert.Equal(HttpStatusCode.OK, restResult.StatusCode);
        using var restJson = JsonDocument.Parse(await restResult.Content.ReadAsStringAsync());
        Assert.Equal(body, Property(Property(restJson.RootElement, "data"), "contentFa").GetString());
        using var verify = _factory.Services.CreateScope();
        var persisted = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True((await persisted.Articles.SingleAsync(a => a.Id == articleId)).IsPublished);
        Assert.False((await persisted.Articles.SingleAsync(a => a.Id == draftId)).IsPublished);
        Assert.True((await persisted.VocabularyWords.IgnoreQueryFilters().SingleAsync(w => w.Id == deletedWordId)).IsDeleted);
    }

    private static JsonElement Data(JsonElement result)
    {
        Assert.True(Property(result, "ok").GetBoolean(), result.ToString());
        return Property(result, "data");
    }

    private static string? Error(JsonElement result)
    {
        Assert.False(Property(result, "ok").GetBoolean(), result.ToString());
        Assert.True(!TryProperty(result, "data", out var data) || data.ValueKind == JsonValueKind.Null);
        return Property(result, "error").GetString();
    }

    private static JsonElement Property(JsonElement obj, string name) =>
        TryProperty(obj, name, out var value) ? value : throw new InvalidOperationException("Missing MCP result field: " + name);

    private static bool TryProperty(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var p in obj.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }
        value = default;
        return false;
    }
}
