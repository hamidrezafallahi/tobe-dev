using System.Net;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class SeoSsrFact : FactAttribute
{
    public SeoSsrFact()
    {
        if (Environment.GetEnvironmentVariable("TOBE_SSR_ACCEPTANCE") != "true")
            Skip = "Opt-in loopback API gateway for the built frontend SSR acceptance script.";
    }
}

/// <summary>Exposes only the disposable seeded fixture, never a shared database.</summary>
public sealed class SeoSsrAcceptanceTests(InstituteApiFactory factory) : IClassFixture<InstituteApiFactory>
{
    [SeoSsrFact]
    public async Task Serve_disposable_public_API_until_SSR_validation_finishes()
    {
        using var api = factory.CreateClient();
        using var gateway = new HttpListener();
        gateway.Prefixes.Add("http://127.0.0.1:5197/");
        gateway.Start();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var completed = false;
        while (!timeout.IsCancellationRequested)
        {
            HttpListenerContext context;
            try { context = await gateway.GetContextAsync().WaitAsync(timeout.Token); }
            catch (OperationCanceledException) { break; }
            if (context.Request.RawUrl == "/__seo-acceptance-finish" && context.Request.HttpMethod == "POST")
            {
                context.Response.StatusCode = 204;
                context.Response.Close();
                completed = true;
                break;
            }
            try
            {
                using var response = await api.GetAsync(context.Request.RawUrl);
                context.Response.StatusCode = (int)response.StatusCode;
                context.Response.ContentType = response.Content.Headers.ContentType?.ToString() ?? "application/json";
                await context.Response.OutputStream.WriteAsync(await response.Content.ReadAsByteArrayAsync());
            }
            catch { context.Response.StatusCode = 502; }
            finally { context.Response.Close(); }
        }
        Assert.True(completed, "Run the frontend SEO script then POST the loopback finish endpoint within three minutes.");
    }
}
