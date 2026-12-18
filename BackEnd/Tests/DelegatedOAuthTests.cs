using Api.AgentInterface;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.Client;
using Npgsql;
using OpenIddict.Abstractions;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

[Collection("MCP OAuth PostgreSQL")]
public sealed class DelegatedOAuthTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    public DelegatedOAuthTests(InstituteApiFactory factory) => _factory = factory;

    [Fact]
    public void Delegated_descriptor_denies_workload_scopes_and_nonexact_callbacks()
    {
        const string resource = "https://localhost/mcp/user";
        const string callback = "https://agent.example/callback";
        Assert.Throws<InvalidOperationException>(() => DelegatedOAuth.Descriptor("workload-client", callback, [AgentScopes.ProfileRead], resource));
        Assert.Throws<InvalidOperationException>(() => DelegatedOAuth.Descriptor("delegated-client", callback, [AgentScopes.ArticlesPublish], resource));
        Assert.Throws<InvalidOperationException>(() => DelegatedOAuth.Descriptor("delegated-client", callback + "?x=1", [AgentScopes.ProfileRead], resource));
        Assert.Throws<InvalidOperationException>(() => DelegatedOAuth.Descriptor("delegated-client", callback, [AgentScopes.ProfileRead], "https://localhost/mcp/service"));
    }

    [McpOAuthPostgresFact]
    public async Task Code_pkce_human_consent_and_current_session_are_required()
    {
        var connection = Environment.GetEnvironmentVariable("B_MCP_OAUTH_TEST_CONNECTION")!;
        var parsed = new NpgsqlConnectionStringBuilder(connection);
        Assert.Contains(parsed.Host, new[] { "127.0.0.1", "localhost" });
        Assert.Equal("tobe_mcp_identity_ci", parsed.Database);
        using var rest = _factory.CreateClient();
        int userId, sessionId, ownAttemptId, foreignAttemptId, teacherId, teacherSessionId, teacherClassId, foreignClassId;
        await using (var seed = _factory.Services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<AppDbContext>();
            var roleId = await db.Users.Where(u => u.Role.Name == "Student").Select(u => u.RoleId).FirstAsync();
            var actor = User.Create(null, "synthetic-hash", "MCP", "consent fixture", roleId,
                phone: "+12025550123", username: "mcp." + Guid.NewGuid().ToString("N"), isForeignNational: true);
            db.Users.Add(actor);
            await db.SaveChangesAsync();
            var session = RefreshToken.Create(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), DateTime.UtcNow.AddHours(1), actor.Id);
            db.RefreshTokens.Add(session);
            await db.SaveChangesAsync();
            userId = actor.Id; sessionId = session.Id;
            var other = User.Create(null, "synthetic-hash", "MCP", "foreign student fixture", roleId,
                phone: "+12025550123", username: "mcp." + Guid.NewGuid().ToString("N"), isForeignNational: true);
            var test = PlacementTest.Create("MCP admission fixture", true);
            db.Users.Add(other); db.PlacementTests.Add(test);
            await db.SaveChangesAsync();
            var own = PlacementAttempt.Start(userId, test.Id);
            var foreign = PlacementAttempt.Start(other.Id, test.Id);
            own.Complete(1, 2); foreign.Complete(2, 2);
            db.PlacementAttempts.AddRange(own, foreign);
            await db.SaveChangesAsync();
            ownAttemptId = own.Id; foreignAttemptId = foreign.Id;
            var teacherRole = await db.Users.Where(u => u.Role.Name == "Teacher").Select(u => u.RoleId).FirstAsync();
            var teacher = User.Create(null, "synthetic-hash", "MCP", "teacher fixture", teacherRole,
                phone: "+12025550123", username: "mcp." + Guid.NewGuid().ToString("N"), isForeignNational: true);
            db.Users.Add(teacher);
            await db.SaveChangesAsync();
            var teacherSession = RefreshToken.Create(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), DateTime.UtcNow.AddHours(1), teacher.Id);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var marker = "mcp-" + Guid.NewGuid().ToString("N");
            var term = AcademicTerm.Create(marker, marker[..20], today, today.AddDays(40));
            db.RefreshTokens.Add(teacherSession);
            db.AcademicTerms.Add(term);
            await db.SaveChangesAsync();
        var catalogCourse = Course.Create(Guid.NewGuid().ToString(), Guid.NewGuid().ToString());
        db.Courses.Add(catalogCourse);
        await db.SaveChangesAsync();
            var teacherClass = Class.Create(catalogCourse.Id, "MCP own teaching class", "A1", term.Id, 12, 90, teacher.Id, 8);
            var foreignTeacherClass = Class.Create(catalogCourse.Id, "MCP foreign teaching class", "A1", term.Id, 12, 90, null, 8);
            db.Classes.AddRange(teacherClass, foreignTeacherClass);
            await db.SaveChangesAsync();
            teacherId = teacher.Id; teacherSessionId = teacherSession.Id;
            teacherClassId = teacherClass.Id; foreignClassId = foreignTeacherClass.Id;
        }
        var id = "delegated-" + Guid.NewGuid().ToString("N");
        var bridge = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        const string callback = "https://agent.example/callback";
        const string resource = "https://localhost/mcp/user";
        var verifier = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var state = Guid.NewGuid().ToString("N");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["McpIdentity:Enabled"] = "true", ["AgentInterface:ServiceEnabled"] = "true",
            ["AgentInterface:UserEnabled"] = "true",
            ["AgentInterface:PlacementEnrollmentEnabled"] = "true",
            ["AgentInterface:StudentPortalEnabled"] = "true", ["AgentInterface:TeacherPortalEnabled"] = "true", ["AgentInterface:PublicOrigin"] = "https://localhost/",
            ["McpIdentity:Issuer"] = "https://localhost/api/mcp-identity/",
            ["McpIdentity:ConsentOrigin"] = "https://localhost/",
            ["McpIdentity:ConsentBridgeSecret"] = bridge,
            ["ConnectionStrings:McpIdentity"] = connection,
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused_school_ci",
            [$"McpIdentity:DelegatedClients:{id}"] = "true"
        });
        builder.Services.AddScoped<IServiceScope>(_ => _factory.Services.CreateScope());
        builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IServiceScope>().ServiceProvider.GetRequiredService<IUnitOfWork>());
        builder.Services.AddMediatR(o =>
        {
            o.TypeEvaluator = t => t == typeof(ResolveAgentSessionHandler) ||
                t == typeof(ListAgentPlacementOptionsHandler) || t == typeof(ListOwnAgentPlacementAttemptsHandler) ||
                t == typeof(ListOwnAgentEnrollmentsHandler) || t == typeof(ListOwnAgentWaitlistHandler) || t == typeof(StudentPortalReadHandler) || t == typeof(TeacherPortalReadHandler) ||
                t == typeof(LanguageInstitute.Application.Features.Gradebook.GetClassGradebookQueryHandler);
            o.RegisterServicesFromAssemblyContaining<ResolveAgentSessionHandler>();
        });
        var humanKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(64));
        builder.Services.AddAuthentication("Bearer").AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = "web-test", ValidateAudience = true, ValidAudience = "web-test",
            ValidateLifetime = true, ClockSkew = TimeSpan.Zero, ValidateIssuerSigningKey = true,
            IssuerSigningKey = humanKey
        });
        var human = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("web-test", "web-test",
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(ClaimTypes.Role, "Student"),
                new Claim("tobe_session_id", sessionId.ToString())],
            expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new SigningCredentials(humanKey, SecurityAlgorithms.HmacSha256)));
        var teacherHuman = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("web-test", "web-test",
            [new Claim(ClaimTypes.NameIdentifier, teacherId.ToString()), new Claim(ClaimTypes.Role, "Teacher"),
                new Claim("tobe_session_id", teacherSessionId.ToString())],
            expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new SigningCredentials(humanKey, SecurityAlgorithms.HmacSha256)));
        Assert.True(McpOAuthHosting.AddWorkload(builder.Services, builder.Configuration, builder.Environment));
        Assert.True(AgentInterfaceHosting.AddPublic(builder.Services, builder.Configuration, builder.Environment, true, true));
        await using var app = builder.Build();
        McpOAuthHosting.UseIssuerGuard(app);
        AgentInterfaceHosting.UseTransportGuard(app, true, true);
        app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
        McpOAuthHosting.MapEndpoints(app);
        AgentInterfaceHosting.MapWorkload(app); AgentInterfaceHosting.MapDelegated(app);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<McpIdentityDbContext>();
            Assert.False(db.Database.HasPendingModelChanges());
            await db.Database.MigrateAsync();
            var apps = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            await apps.CreateAsync(DelegatedOAuth.Descriptor(id, callback, [AgentScopes.ProfileRead, AgentScopes.TeacherClassesRead, AgentScopes.StudentPlacementRead, AgentScopes.StudentClassesRead, AgentScopes.TeacherAttendanceRead, AgentScopes.TeacherAssignmentsRead, AgentScopes.TeacherGradebookRead], resource));
        }
        await app.StartAsync();
        using var http = app.GetTestClient();
        http.BaseAddress = new Uri("https://localhost/");
        Dictionary<string, string> Fields(string scope = AgentScopes.ProfileRead) => new()
        {
            ["client_id"] = id, ["redirect_uri"] = callback, ["response_type"] = "code",
            ["scope"] = scope, ["state"] = state, ["code_challenge"] = challenge, ["code_challenge_method"] = "S256",
            ["resource"] = resource, ["response_mode"] = "query"
        };
        string NewTicket() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        async Task<HttpResponseMessage> Approve(string scope = AgentScopes.ProfileRead, string decision = "approve", bool proof = true,
            string? ticket = null, long? expires = null, string? bearer = null)
        {
            var fields = Fields(scope); fields["decision"] = decision;
            fields["consent_ticket"] = ticket ?? NewTicket();
            fields["consent_expires"] = (expires ?? DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeMilliseconds())
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
            using var req = new HttpRequestMessage(HttpMethod.Post, DelegatedOAuth.AuthorizePath);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer ?? human);
            if (proof) req.Headers.Add("X-Tobe-Consent-Bridge", bridge);
            req.Content = new FormUrlEncodedContent(fields);
            return await http.SendAsync(req);
        }
        async Task<HttpResponseMessage> Exchange(string code, string proof)
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code", ["client_id"] = id, ["code"] = code,
                ["code_verifier"] = proof, ["redirect_uri"] = callback, ["resource"] = resource
            });
            return await http.PostAsync(McpOAuthHosting.TokenPath, form);
        }
        async Task<HttpResponseMessage> Raw(string path, string? token = null)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, path);
            req.Headers.Accept.ParseAdd("application/json, text/event-stream");
            req.Headers.Add("MCP-Protocol-Version", "2025-11-25");
            if (token != null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Content = new StringContent("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}", Encoding.UTF8, "application/json");
            return await http.SendAsync(req);
        }
        async Task<HttpResponseMessage> GrantRequest(string? grantId = null, bool proof = true, string? bearer = null)
        {
            using var req = new HttpRequestMessage(grantId == null ? HttpMethod.Get : HttpMethod.Post, DelegatedOAuth.GrantsPath);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer ?? human);
            if (proof) req.Headers.Add("X-Tobe-Consent-Bridge", bridge);
            if (grantId != null) req.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_id"] = grantId });
            return await http.SendAsync(req);
        }

        using var metadata = await http.GetAsync(McpResourceBoundary.DelegatedMetadataPath);
        Assert.Equal(HttpStatusCode.OK, metadata.StatusCode);
        using var noToken = await Raw("/mcp/user");
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        using var webDenied = await Raw("/mcp/user", human);
        Assert.Equal(HttpStatusCode.Unauthorized, webDenied.StatusCode);

        using var start = await http.GetAsync(QueryHelpers.AddQueryString(DelegatedOAuth.AuthorizePath,
            Fields().ToDictionary(x => x.Key, x => (string?)x.Value)));
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal("/auth/agent-consent", start.Headers.Location!.AbsolutePath);
        using var noBridge = await Approve(proof: false);
        Assert.False(noBridge.Headers.Location?.Query.Contains("code=") == true);
        using var wrongRole = await Approve(AgentScopes.TeacherClassesRead);
        Assert.False(wrongRole.Headers.Location?.Query.Contains("code=") == true);
        var deniedTicket = NewTicket();
        using var denied = await Approve(decision: "deny", ticket: deniedTicket);
        Assert.False(denied.Headers.Location?.Query.Contains("code=") == true);
        using var deniedReplay = await Approve(ticket: deniedTicket);
        Assert.False(deniedReplay.Headers.Location?.Query.Contains("code=") == true);
        using var expired = await Approve(expires: DateTimeOffset.UtcNow.AddSeconds(-1).ToUnixTimeMilliseconds());
        Assert.False(expired.Headers.Location?.Query.Contains("code=") == true);
        var sharedTicket = NewTicket();
        var concurrent = await Task.WhenAll(Approve(ticket: sharedTicket), Approve(ticket: sharedTicket));
        using var approved = Assert.Single(concurrent.Where(r => r.Headers.Location?.Query.Contains("code=") == true));
        using var duplicate = Assert.Single(concurrent.Where(r => r.Headers.Location?.Query.Contains("code=") != true));
        Assert.Equal(HttpStatusCode.Redirect, approved.StatusCode);
        Assert.Equal(callback, approved.Headers.Location!.GetLeftPart(UriPartial.Path));
        var response = QueryHelpers.ParseQuery(approved.Headers.Location.Query);
        Assert.Equal(state, response["state"].ToString());
        var code = Assert.Single(response["code"])!;
        using var good = await Exchange(code, verifier);
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
        using var json = JsonDocument.Parse(await good.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("access_token").GetString()!;
        Assert.False(json.RootElement.TryGetProperty("refresh_token", out _));
        using var replay = await Exchange(code, verifier);
        Assert.False(replay.IsSuccessStatusCode);
        // Replaying a redeemed code may revoke its associated token. Use a fresh consent for admission.
        using var approved2 = await Approve();
        var code2 = Assert.Single(QueryHelpers.ParseQuery(approved2.Headers.Location!.Query)["code"])!;
        using var good2 = await Exchange(code2, verifier);
        Assert.Equal(HttpStatusCode.OK, good2.StatusCode);
        using var json2 = JsonDocument.Parse(await good2.Content.ReadAsStringAsync());
        token = json2.RootElement.GetProperty("access_token").GetString()!;
        using var sdk = app.GetTestClient();
        sdk.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(
            new() { Endpoint = new Uri(resource), Name = "delegated-consent-test" }, sdk));
        Assert.Equal(new[] { "get_my_profile" }, (await client.ListToolsAsync()).Select(t => t.Name).ToArray());
        var profile = await client.CallToolAsync("get_my_profile", new Dictionary<string, object?>());
        Assert.NotEqual(true, profile.IsError);
        Assert.Contains("MCP consent fixture", JsonSerializer.Serialize(profile));
        using var admissionApproval = await Approve(AgentScopes.StudentPlacementRead + " " + AgentScopes.StudentClassesRead);
        var admissionCode = Assert.Single(QueryHelpers.ParseQuery(admissionApproval.Headers.Location!.Query)["code"])!;
        using var admissionExchange = await Exchange(admissionCode, verifier);
        Assert.Equal(HttpStatusCode.OK, admissionExchange.StatusCode);
        using var admissionJson = JsonDocument.Parse(await admissionExchange.Content.ReadAsStringAsync());
        var admissionToken = admissionJson.RootElement.GetProperty("access_token").GetString()!;
        using var admissionHttp = app.GetTestClient();
        admissionHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admissionToken);
        await using var admission = await McpClient.CreateAsync(new HttpClientTransport(
            new() { Endpoint = new Uri(resource), Name = "student-admission-test" }, admissionHttp));
        var admissionTools = await admission.ListToolsAsync();
        Assert.Equal(new[] { "list_my_enrollments", "list_my_learning_resources", "list_my_live_sessions", "list_my_placement_attempts", "list_my_schedule", "list_my_waitlist", "list_placement_options" },
            admissionTools.Select(t => t.Name).Order().ToArray());
        var toolSchema = JsonSerializer.Serialize(admissionTools.Single(t => t.Name == "list_my_placement_attempts").ProtocolTool);
        Assert.DoesNotContain("userId", toolSchema, StringComparison.OrdinalIgnoreCase);
        var result = await admission.CallToolAsync("list_my_placement_attempts",
            new Dictionary<string, object?> { ["limit"] = 20 });
        Assert.NotEqual(true, result.IsError);
        var wire = JsonSerializer.SerializeToElement(result);
        static JsonElement Prop(JsonElement value, string name) =>
            value.EnumerateObject().Single(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
        var structured = wire.EnumerateObject().FirstOrDefault(p => p.Name.Equals("structuredContent", StringComparison.OrdinalIgnoreCase)).Value;
        var payload = structured.ValueKind == JsonValueKind.Object ? structured :
            JsonDocument.Parse(Prop(Prop(wire, "content")[0], "text").GetString()!).RootElement;
        var records = Prop(Prop(payload, "data"), "records").EnumerateArray().ToArray();
        Assert.Contains(records, a => Prop(a, "id").GetInt32() == ownAttemptId);
        Assert.DoesNotContain(records, a => Prop(a, "id").GetInt32() == foreignAttemptId);
        Assert.DoesNotContain("answers", payload.GetRawText(), StringComparison.OrdinalIgnoreCase);

        using var teacherApproval = await Approve(AgentScopes.TeacherClassesRead + " " + AgentScopes.TeacherAttendanceRead +
            " " + AgentScopes.TeacherAssignmentsRead + " " + AgentScopes.TeacherGradebookRead, bearer: teacherHuman);
        var teacherCode = Assert.Single(QueryHelpers.ParseQuery(teacherApproval.Headers.Location!.Query)["code"])!;
        using var teacherExchange = await Exchange(teacherCode, verifier);
        Assert.Equal(HttpStatusCode.OK, teacherExchange.StatusCode);
        using var teacherJson = JsonDocument.Parse(await teacherExchange.Content.ReadAsStringAsync());
        using var teacherHttp = app.GetTestClient();
        teacherHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacherJson.RootElement.GetProperty("access_token").GetString()!);
        await using var teaching = await McpClient.CreateAsync(new HttpClientTransport(
            new() { Endpoint = new Uri(resource), Name = "teacher-portal-test" }, teacherHttp));
        var teacherTools = await teaching.ListToolsAsync();
        Assert.Equal(new[] { "list_my_assignment_submissions", "list_my_class_assignments", "list_my_class_attendance",
            "list_my_class_gradebook", "list_my_class_roster", "list_my_teaching_classes", "list_my_teaching_live_sessions", "list_my_teaching_schedule" },
            teacherTools.Select(t => t.Name).Order().ToArray());
        Assert.DoesNotContain("teacherId", JsonSerializer.Serialize(teacherTools.Single(t => t.Name == "list_my_class_roster").ProtocolTool),
            StringComparison.OrdinalIgnoreCase);
        var classResult = await teaching.CallToolAsync("list_my_teaching_classes", new Dictionary<string, object?> { ["limit"] = 20 });
        Assert.NotEqual(true, classResult.IsError);
        Assert.Contains("MCP own teaching class", JsonSerializer.Serialize(classResult));
        Assert.DoesNotContain("MCP foreign teaching class", JsonSerializer.Serialize(classResult));
        var ownRoster = await teaching.CallToolAsync("list_my_class_roster", new Dictionary<string, object?> { ["classId"] = teacherClassId });
        Assert.NotEqual(true, ownRoster.IsError);
        Assert.DoesNotContain("not_found", JsonSerializer.Serialize(ownRoster));
        var deniedRoster = await teaching.CallToolAsync("list_my_class_roster", new Dictionary<string, object?> { ["classId"] = foreignClassId });
        Assert.Contains("not_found", JsonSerializer.Serialize(deniedRoster));

        using var machineDenied = await Raw("/mcp/service", token);
        Assert.Equal(HttpStatusCode.Forbidden, machineDenied.StatusCode);
        using var withoutBridge = await GrantRequest(proof: false);
        Assert.Equal(HttpStatusCode.Forbidden, withoutBridge.StatusCode);
        using var agentDenied = await GrantRequest(bearer: token);
        Assert.Equal(HttpStatusCode.Unauthorized, agentDenied.StatusCode);

        string foreignId;
        await using (var foreignScope = app.Services.CreateAsyncScope())
        {
            var apps = foreignScope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var grants = foreignScope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
            var registered = (await apps.FindByClientIdAsync(id))!;
            var foreign = new OpenIddictAuthorizationDescriptor
            {
                ApplicationId = await apps.GetIdAsync(registered),
                Subject = DelegatedOAuth.SubjectPrefix + (userId + 1000000),
                Status = OpenIddictConstants.Statuses.Valid,
                Type = OpenIddictConstants.AuthorizationTypes.Permanent
            };
            foreign.Scopes.Add(AgentScopes.ProfileRead);
            foreign.Properties[DelegatedOAuth.SessionClaim] = JsonSerializer.SerializeToElement(sessionId.ToString());
            foreign.Properties[DelegatedOAuth.RoleClaim] = JsonSerializer.SerializeToElement("Student");
            var entry = await grants.CreateAsync(foreign);
            foreignId = (await grants.GetIdAsync(entry))!;
        }
        using var listed = await GrantRequest();
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        using var listJson = JsonDocument.Parse(await listed.Content.ReadAsStringAsync());
        var ownIds = listJson.RootElement.GetProperty("grants").EnumerateArray()
            .Select(g => g.GetProperty("id").GetString()!).ToArray();
        Assert.NotEmpty(ownIds);
        Assert.DoesNotContain(foreignId, ownIds);
        using var foreignDenied = await GrantRequest(foreignId);
        Assert.Equal(HttpStatusCode.NotFound, foreignDenied.StatusCode);
        foreach (var ownId in ownIds)
        {
            using var revoked = await GrantRequest(ownId);
            Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        }
        using var repeated = await GrantRequest(ownIds[0]);
        Assert.Equal(HttpStatusCode.NotFound, repeated.StatusCode);
        using var revokedToken = await Raw("/mcp/user", token);
        Assert.Contains(revokedToken.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });

        using var approved3 = await Approve();
        var code3 = Assert.Single(QueryHelpers.ParseQuery(approved3.Headers.Location!.Query)["code"])!;
        using var good3 = await Exchange(code3, verifier);
        Assert.Equal(HttpStatusCode.OK, good3.StatusCode);
        using var json3 = JsonDocument.Parse(await good3.Content.ReadAsStringAsync());
        token = json3.RootElement.GetProperty("access_token").GetString()!;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var current = (await db.RefreshTokens.FindAsync(sessionId))!;
            current.Revoke();
            await db.SaveChangesAsync();
        }
        using var sessionDenied = await Raw("/mcp/user", token);
        Assert.Equal(HttpStatusCode.Forbidden, sessionDenied.StatusCode);
    }
}
