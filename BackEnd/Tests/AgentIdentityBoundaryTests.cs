using Api.AgentInterface;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class AgentIdentityBoundaryTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    public AgentIdentityBoundaryTests(InstituteApiFactory factory) => _factory = factory;

    private static IConfiguration Origin() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["AgentInterface:PublicOrigin"] = "https://localhost:444/" }).Build();

    [Fact]
    public void Resources_and_scope_families_are_disjoint()
    {
        var config = Origin();
        Assert.Equal("https://localhost:444/mcp/service", McpResourceBoundary.Resource(config, McpResourceKind.Workload));
        Assert.Equal("https://localhost:444/mcp/user", McpResourceBoundary.Resource(config, McpResourceKind.DelegatedUser));
        Assert.Equal(McpResourceKind.Unknown, McpResourceBoundary.Classify("/mcp/service/"));
        Assert.Equal(McpResourceKind.Unknown, McpResourceBoundary.Classify("/MCP/user"));
        Assert.True(McpResourceBoundary.HasExactProtectedAudience(config, McpResourceKind.Workload, ["https://localhost:444/mcp/service"]));
        Assert.False(McpResourceBoundary.HasExactProtectedAudience(config, McpResourceKind.Workload, ["https://localhost:444/mcp/user"]));
        Assert.False(McpResourceBoundary.HasExactProtectedAudience(config, McpResourceKind.Workload, ["https://localhost:444/mcp/service", "website"]));
        Assert.False(McpResourceBoundary.HasExactProtectedAudience(config, McpResourceKind.DelegatedUser, ["https://localhost:444"]));
        Assert.False(McpResourceBoundary.HasExactProtectedAudience(config, McpResourceKind.Public, ["https://localhost:444/mcp"]));
        Assert.True(McpResourceBoundary.IsResourceScope(McpResourceKind.Workload, AgentScopes.ArticlesDraftWrite));
        Assert.False(McpResourceBoundary.IsResourceScope(McpResourceKind.DelegatedUser, AgentScopes.ArticlesPublish));
        Assert.False(McpResourceBoundary.IsResourceScope(McpResourceKind.Workload, AgentScopes.StudentInvoicesRead));
        Assert.False(McpResourceBoundary.IsResourceScope(McpResourceKind.Public, AgentScopes.ProfileRead));
        Assert.False(McpResourceBoundary.IsResourceScope(McpResourceKind.Workload, "articles.*"));
    }

    [Theory]
    [InlineData("ServiceEnabled", false)]
    [InlineData("ServiceEnabled", true)]
    [InlineData("UserEnabled", false)]
    [InlineData("UserEnabled", true)]
    public void Protected_activation_fails_closed_even_when_public_disabled(string flag, bool publicEnabled)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        var config = Origin();
        config["AgentInterface:" + flag] = "true";
        config["AgentInterface:Enabled"] = publicEnabled.ToString();
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => AgentInterfaceHosting.AddPublic(services, config, builder.Environment));
        Assert.Empty(services);
    }

    [Fact]
    public void Role_token_and_current_grant_must_all_agree()
    {
        var scope = AgentScopes.StudentClassesRead;
        Assert.True(AgentScopes.CanUseDelegatedScope("Student", [scope], [scope], scope));
        Assert.False(AgentScopes.CanUseDelegatedScope("Teacher", [scope], [scope], scope));
        Assert.False(AgentScopes.CanUseDelegatedScope("Developer", [scope], [scope], scope));
        Assert.False(AgentScopes.CanUseDelegatedScope("Student", [scope], [], scope));
        Assert.False(AgentScopes.CanUseDelegatedScope("Student", [], [scope], scope));
        Assert.False(AgentScopes.CanUseDelegatedScope("Student", [AgentScopes.ArticlesPublish], [AgentScopes.ArticlesPublish], AgentScopes.ArticlesPublish));
    }

    [Fact]
    public async Task Current_user_resolution_uses_immutable_id_and_current_database_role()
    {
        using var rest = _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var marker = "mcp." + Guid.NewGuid().ToString("N");
        var studentRole = await db.Users.Where(u => u.Role.Name == "Student").Select(u => u.RoleId).FirstAsync();
        var teacherRole = await db.Users.Where(u => u.Role.Name == "Teacher").Select(u => u.RoleId).FirstAsync();
        var user = User.Create(null, "synthetic-hash", "MCP", "identity fixture", studentRole, phone: "+12025550123", username: marker, isForeignNational: true);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var initial = await sender.Send(new ResolveAgentUser(user.Id));
        Assert.Equal(new AgentUserIdentity(user.Id, "Student"), initial);
        user.ChangeRole(teacherRole);
        await db.SaveChangesAsync();
        Assert.Equal(new AgentUserIdentity(user.Id, "Teacher"), await sender.Send(new ResolveAgentUser(user.Id)));
        user.SetMustChangePassword(true);
        await db.SaveChangesAsync();
        Assert.Null(await sender.Send(new ResolveAgentUser(user.Id)));
        user.SetMustChangePassword(false);
        user.SetActive(false);
        await db.SaveChangesAsync();
        Assert.Null(await sender.Send(new ResolveAgentUser(user.Id)));
        user.SetActive(true);
        user.SoftDelete(null);
        await db.SaveChangesAsync();
        Assert.Null(await sender.Send(new ResolveAgentUser(user.Id)));
        Assert.Null(await sender.Send(new ResolveAgentUser(int.MaxValue)));
    }
}
