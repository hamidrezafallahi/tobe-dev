using LanguageInstitute.Application.Capabilities.StudioArticles;
using LanguageInstitute.Application.Features.Articles;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class StudioArticleTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    public StudioArticleTests(InstituteApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Durable_draft_signed_publication_and_reconciliation_use_existing_articles()
    {
        using var rest = _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var role = await db.Users.Where(u => u.Role.Name == "Teacher").Select(u => u.RoleId).FirstAsync();
        var author = User.Create(null, "synthetic-hash", "Studio", "fixture author", role,
            phone: "+12025550123", username: "studio." + Guid.NewGuid().ToString("N"), isForeignNational: true);
        db.Users.Add(author);
        await db.SaveChangesAsync();
        using var signing = RSA.Create(2048);
        var client = "workload-" + Guid.NewGuid().ToString("N");
        const string resource = "https://api.example.test/mcp/service";
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AgentInterface:StudioArticlesEnabled"] = "true",
            ["AgentInterface:PublicOrigin"] = "https://api.example.test/",
            ["StudioArticles:PublishEnabled"] = "true",
            ["StudioArticles:PublicOrigin"] = "https://school.example.test/",
            [$"StudioArticles:Authors:{client}"] = author.Id.ToString(),
            [$"StudioArticles:ApprovalKeys:{client}:KeyId"] = "key-fixture",
            [$"StudioArticles:ApprovalKeys:{client}:PublicKeyPem"] = signing.ExportSubjectPublicKeyInfoPem()
        }).Build();
        var handler = new StudioArticleHandler(uow, config, new StudioArticleWriteScope(db));
        var suffix = Guid.NewGuid().ToString("N");
        var slug = "studio-fixture-" + suffix;
        var draftKey = "draft-" + suffix;
        var publishKey = "publish-" + suffix;
        var input = new ArticleDraftInput("content-article-v2", "draft", slug, "content-"+suffix, 1, "intent-"+suffix,
            new string('a',64), new ArticleTranslations(new ArticleLocalized("Fixture title", "<p>Introduction</p>",
                "<h2>Heading</h2><p>Body <strong>bold</strong></p>", "<p>Conclusion</p>", "Excerpt", "Description", "keyword"), null));
        var first = await handler.Handle(new CreateStudioDraft(client, draftKey, input), default);
        Assert.Equal(201, first.StatusCode);
        var receipt = JsonSerializer.SerializeToElement(first.Payload);
        Assert.Equal("draft", receipt.GetProperty("status").GetString());
        var id = int.Parse(receipt.GetProperty("id").GetString()!);
        Assert.False(await db.Articles.Where(a=>a.Id==id).Select(a=>a.IsPublished).SingleAsync());
        Assert.Contains("## Heading", await db.Articles.Where(a=>a.Id==id).Select(a=>a.ContentFa).SingleAsync());
        Assert.False((await sender.Send(new GetArticleBySlugQuery(slug))).IsSuccess);
        Assert.Equal(200, (await handler.Handle(new CreateStudioDraft(client, draftKey, input), default)).StatusCode);
        Assert.Equal(409, (await handler.Handle(new CreateStudioDraft(client, draftKey, input with { IntentId="other-intent" }), default)).StatusCode);
        Assert.Equal(404, (await handler.Handle(new GetStudioArticleOperation("workload-other", draftKey), default)).StatusCode);
        Assert.Equal(422, (await handler.Handle(new CreateStudioDraft(client, "draft-invalid-"+suffix,
            input with { Translations = new ArticleTranslations(input.Translations!.Fa! with { Body="<script>bad</script>" }, null) }), default)).StatusCode);
        var article = await db.Articles.SingleAsync(a=>a.Id==id);
        var content = new ArticleInput("Changed", "Intro", "Body", null, null, null, null,
            null, null, null, null, null, null, null, slug, null, author.Id, null, true);
        Assert.Equal(409, (await sender.Send(new UpdateArticleCommand(id, content, author.Id))).StatusCode);
        Assert.Equal(409, (await sender.Send(new DeleteArticleCommand(id, author.Id))).StatusCode);
        var revision = new ArticleRevisionInput(1, input.ContentHash, article.IntegrationSnapshotHash, input.IntentId, client);
        Assert.Equal(403, (await handler.Handle(new PublishStudioDraft(client, publishKey, id, revision, resource), default)).StatusCode);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var approval = new SignedArticleApproval("key-fixture", "approval-"+suffix, "approver", 1,
            receipt.GetProperty("draft_version").GetString(), now, now+90, null);
        string url = "https://school.example.test/articles/" + slug;
        string Sign(string target) => Convert.ToBase64String(signing.SignData(
            StudioArticleHandler.ApprovalMessage(resource, article, publishKey, approval, target),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        var wrong = revision with { Approval = approval with { Signature = Sign("https://school.example.test/fa/blog/"+slug) } };
        Assert.Equal(403, (await handler.Handle(new PublishStudioDraft(client, publishKey, id, wrong, resource), default)).StatusCode);
        Assert.False(article.IsPublished);
        var approved = revision with { Approval = approval with { Signature = Sign(url) } };
        var published = await handler.Handle(new PublishStudioDraft(client, publishKey, id, approved, resource), default);
        Assert.Equal(200, published.StatusCode);
        Assert.Equal(url, JsonSerializer.SerializeToElement(published.Payload).GetProperty("url").GetString());
        db.ChangeTracker.Clear();
        Assert.True((await sender.Send(new GetArticleBySlugQuery(slug))).IsSuccess);
        Assert.Equal(200, (await handler.Handle(new PublishStudioDraft(client, publishKey, id, approved, resource), default)).StatusCode);
        var reconciled = await handler.Handle(new GetStudioArticleOperation(client, publishKey), default);
        Assert.Equal("published", JsonSerializer.SerializeToElement(reconciled.Payload).GetProperty("status").GetString());
        Assert.Equal(1, await db.Articles.CountAsync(a=>a.IntegrationClient==client));

        // Optional managed revisions: base Studio profile cannot create a later revision or bypass its approval.
        var next = input with { Revision = 2, Slug = slug + "-revision-2", IntentId = "next-" + suffix,
            ContentHash = new string('b', 64), Translations = new ArticleTranslations(
                input.Translations!.Fa! with { Title = "Revised title", Body = "<p>Revised body</p>" }, null) };
        var original = await db.Articles.AsNoTracking().SingleAsync(a=>a.Id==id);
        var revisionKey = "revision-" + suffix;
        var createRevision = new CreateOwnedStudioRevision(client, revisionKey, id, 1, original.IntegrationSnapshotHash!, next);
        Assert.Equal(403, (await handler.Handle(createRevision, default)).StatusCode);
        config[$"StudioArticles:RevisionClients:{client}"] = "true";
        config[$"StudioArticles:LifecycleClients:{client}"] = "true";
        Assert.Equal(409, (await handler.Handle(new CreateStudioDraft(client, "draft-next-"+suffix, next), default)).StatusCode);
        Assert.Equal(404, (await handler.Handle(new GetOwnedStudioArticle(client, id+1000000), default)).StatusCode);
        var nextDraft = await handler.Handle(createRevision, default);
        Assert.Equal(201, nextDraft.StatusCode);
        var nextReceipt = JsonSerializer.SerializeToElement(nextDraft.Payload);
        var nextId = int.Parse(nextReceipt.GetProperty("id").GetString()!);
        Assert.Equal(200, (await handler.Handle(createRevision, default)).StatusCode);
        Assert.Equal(409, (await handler.Handle(createRevision with { Key = "revision-fork-"+suffix }, default)).StatusCode);
        Assert.Equal(id, (await sender.Send(new GetArticleBySlugQuery(slug))).Data!.Id);
        Assert.False((await sender.Send(new GetArticleBySlugQuery(next.Slug!))).IsSuccess);
        var target = await db.Articles.AsNoTracking().SingleAsync(a=>a.Id==nextId);
        var nextInput = new ArticleRevisionInput(2, next.ContentHash, target.IntegrationSnapshotHash, next.IntentId, client);
        Assert.Equal(409, (await handler.Handle(new PublishStudioDraft(client, "publish-next-"+suffix, nextId, nextInput, resource), default)).StatusCode);
        var plan = await handler.Handle(new PreviewOwnedStudioPublication(client, nextId), default);
        Assert.Equal(200, plan.StatusCode);
        var preview = JsonSerializer.SerializeToElement(plan.Payload);
        Assert.Equal(url, preview.GetProperty("destination").GetString());
        Assert.Equal(id, preview.GetProperty("replaced_article_id").GetInt32());
        var replaceKey = "replace-" + suffix;
        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var nextApproval = new SignedArticleApproval("key-fixture", "approval-next-"+suffix, "approver", 1,
            nextReceipt.GetProperty("draft_version").GetString(), time, time+90, null);
        string SignNext(bool lifecycle) => Convert.ToBase64String(signing.SignData(lifecycle
            ? StudioArticleHandler.LifecycleMessage(resource, target, replaceKey, nextApproval, url, original)
            : StudioArticleHandler.ApprovalMessage(resource, target, replaceKey, nextApproval, url),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        var replacement = new PublishOwnedStudioRevision(client, replaceKey, nextId,
            nextInput with { Approval = nextApproval with { Signature = SignNext(false) } }, resource,
            id, original.IntegrationSnapshotHash, preview.GetProperty("live_version").GetString());
        Assert.Equal(403, (await handler.Handle(replacement, default)).StatusCode);
        Assert.Equal(id, (await sender.Send(new GetArticleBySlugQuery(slug))).Data!.Id);
        replacement = replacement with { Input = nextInput with { Approval = nextApproval with { Signature = SignNext(true) } } };
        Assert.Equal(409, (await handler.Handle(replacement with { LiveVersion = "1" }, default)).StatusCode);
        Assert.Equal(200, (await handler.Handle(replacement, default)).StatusCode);
        db.ChangeTracker.Clear();
        Assert.Equal(nextId, (await sender.Send(new GetArticleBySlugQuery(slug))).Data!.Id);
        Assert.False((await sender.Send(new GetArticleBySlugQuery(next.Slug!))).IsSuccess);
        Assert.Equal(1, await db.Articles.CountAsync(a=>a.IntegrationClient==client && a.IsPublished));
        var retired = await handler.Handle(new GetStudioArticleOperation(client, publishKey), default);
        Assert.Equal("superseded", JsonSerializer.SerializeToElement(retired.Payload).GetProperty("status").GetString());
        Assert.Equal(200, (await handler.Handle(replacement, default)).StatusCode);
        Assert.Equal(403, (await handler.Handle(new EmergencyUnpublishStudioArticle(nextId, author.Id), default)).StatusCode);
        var director = await db.Users.Where(u=>u.Role.Name=="Director" && u.IsActive && !u.IsDeleted && !u.MustChangePassword)
            .Select(u=>u.Id).FirstOrDefaultAsync();
        if (director == 0)
        {
            var directorRole = await db.Roles.Where(r=>r.Name=="Director").Select(r=>r.Id).SingleAsync();
            var actor = User.Create(null, "synthetic-hash", "Studio", "fixture director", directorRole,
                phone: "+12025550123", username: "director." + Guid.NewGuid().ToString("N"), isForeignNational: true);
            db.Users.Add(actor);
            await db.SaveChangesAsync();
            director = actor.Id;
        }
        Assert.Equal(200, (await handler.Handle(new EmergencyUnpublishStudioArticle(nextId, director), default)).StatusCode);
        Assert.False((await sender.Send(new GetArticleBySlugQuery(slug))).IsSuccess);
        var unpublished = await handler.Handle(new GetStudioArticleOperation(client, replaceKey), default);
        Assert.Equal("unpublished", JsonSerializer.SerializeToElement(unpublished.Payload).GetProperty("status").GetString());
        Assert.Equal(2, await db.Articles.CountAsync(a=>a.IntegrationClient==client));
    }
}
