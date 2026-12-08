using Microsoft.Extensions.DependencyInjection;
using Swashbuckle.AspNetCore.Swagger;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>/swagger/v1/swagger.json returns 500 if any single action cannot be described, so build the whole document.</summary>
public class SwaggerDocumentTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;

    public SwaggerDocumentTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _ = factory.CreateClient();
    }

    [Fact]
    public void Swagger_document_builds_for_every_action()
    {
        var provider = _factory.Services.GetRequiredService<ISwaggerProvider>();
        var doc = provider.GetSwagger("v1");
        Assert.Contains("/api/Backup/restore", doc.Paths.Keys);
        Assert.Contains("/api/Users/export.xlsx", doc.Paths.Keys);
    }
}
