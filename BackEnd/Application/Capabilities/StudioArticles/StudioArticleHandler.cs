using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using static LanguageInstitute.Application.Capabilities.StudioArticles.ArticleValidation;

namespace LanguageInstitute.Application.Capabilities.StudioArticles;

public sealed class StudioArticleHandler(IUnitOfWork db, IConfiguration config) :
    IRequestHandler<CreateStudioDraft, ArticleOutcome>,
    IRequestHandler<PublishStudioDraft, ArticleOutcome>,
    IRequestHandler<GetStudioArticleHealth, ArticleOutcome>,
    IRequestHandler<GetStudioArticleOperation, ArticleOutcome>
{
    public const string Feature = "AgentInterface:StudioArticlesEnabled";
    private bool Flag(string name) => bool.TryParse(config[name], out var enabled) && enabled;
    private bool Enabled => Flag(Feature);
    private bool PublishEnabled => Enabled && Flag("StudioArticles:PublishEnabled");
    private int Author(string client) => int.TryParse(config[$"StudioArticles:Authors:{client}"], NumberStyles.None,
        CultureInfo.InvariantCulture, out var author) ? author : 0;
    private static readonly string[] AuthorRoles = ["Director", "Staff", "Teacher", "Developer"];
    private Task<bool> IsAuthor(int id, CancellationToken ct) => db.Users.AnyAsync(u => u.Id == id && u.IsActive &&
        !u.IsDeleted && !u.MustChangePassword && u.Role.IsActive && !u.Role.IsDeleted && AuthorRoles.Contains(u.Role.Name), ct);
    private IQueryable<Article> Owned(string client) => db.Articles.IgnoreQueryFilters()
        .Include(a => a.ArticleTags).Where(a => a.IntegrationClient == client);
    private static ArticleOutcome Error(int status, string code) => ArticleOutcome.Error(status, code);
    private static string N(long value) => value.ToString(CultureInfo.InvariantCulture);
    private string? Url(Article article)
    {
        if (!Uri.TryCreate(config["StudioArticles:PublicOrigin"], UriKind.Absolute, out var origin) ||
            origin.Scheme != "https" || origin.AbsolutePath != "/" || origin.UserInfo.Length != 0 ||
            origin.Query.Length != 0 || origin.Fragment.Length != 0) return null;
        return new Uri(origin, "/articles/" + article.Slug).AbsoluteUri;
    }
    private static ArticleOutcome Receipt(Article a, int statusCode = 200)
    {
        var unchanged = !a.IsDeleted && a.IsActive && a.ArticleTags.Count == 0 && Snapshot(a) == a.IntegrationSnapshotHash &&
            (a.IsPublished == (a.IntegrationPublishKey != null));
        return new(statusCode, new {
            id = N(a.Id), protocol = Protocol, status = !unchanged ? "changed" : a.IsPublished ? "published" : "draft",
            url = unchanged && a.IsPublished ? a.IntegrationPublicUrl : null,
            client_id = a.IntegrationClient, content_id = a.IntegrationContentId, revision = a.IntegrationRevision,
            intent_id = a.IntegrationIntentId, content_hash = a.IntegrationContentHash, snapshot_hash = a.IntegrationSnapshotHash,
            draft_version = a.IntegrationDraftVersion is long v ? N(v) : null,
            external_approval_id = a.IntegrationApprovalId, draft_key = a.IntegrationDraftKey, publish_key = a.IntegrationPublishKey,
            approved_until = (DateTime?)null, published_at = a.PublishedAt is DateTime published ? DateTime.SpecifyKind(published, DateTimeKind.Utc) : (DateTime?)null
        });
    }

    private RSA? PublicKey(string client, out string? keyId)
    {
        keyId = config[$"StudioArticles:ApprovalKeys:{client}:KeyId"];
        var pem = config[$"StudioArticles:ApprovalKeys:{client}:PublicKeyPem"];
        if (!Identifier(keyId) || string.IsNullOrWhiteSpace(pem) || !pem.Contains("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal) ||
            pem.Contains("PRIVATE KEY", StringComparison.Ordinal)) return null;
        var rsa = RSA.Create();
        try { rsa.ImportFromPem(pem); if (rsa.KeySize is >= 2048 and <= 4096) return rsa; }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException) { }
        rsa.Dispose(); return null;
    }

    public static byte[] ApprovalMessage(string resource, Article a, string key, SignedArticleApproval approval, string publicUrl)
        => Encoding.UTF8.GetBytes(string.Join("\n", "content-approval-v2", resource, a.IntegrationClient, N(a.Id),
            a.IntegrationContentId, N(a.IntegrationRevision!.Value), a.IntegrationIntentId, a.IntegrationContentHash,
            a.IntegrationSnapshotHash, a.IntegrationDraftKey, key, approval.DraftVersion, approval.ApprovalId,
            approval.ApproverId, N(approval.PolicyRevision), N(approval.IssuedAt), N(approval.ExpiresAt), approval.KeyId, publicUrl));

    private bool Verify(Article a, PublishStudioDraft r, string url)
    {
        var approval = r.Input.Approval;
        using var key = PublicKey(r.ClientId, out var id);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (approval == null || key == null || approval.KeyId != id || !Identifier(approval.ApprovalId) ||
            !Identifier(approval.ApproverId) || approval.PolicyRevision <= 0 ||
            approval.DraftVersion != N(a.IntegrationDraftVersion!.Value) ||
            approval.IssuedAt < now - 120 || approval.IssuedAt > now + 5 || approval.ExpiresAt <= now ||
            approval.ExpiresAt <= approval.IssuedAt || approval.ExpiresAt > approval.IssuedAt + 120 ||
            approval.Signature is not { Length: >= 344 and <= 684 }) return false;
        try
        {
            var signature = Convert.FromBase64String(approval.Signature);
            return Convert.ToBase64String(signature) == approval.Signature &&
                key.VerifyData(ApprovalMessage(r.Resource, a, r.Key, approval, url), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException) { return false; }
    }

    public async Task<ArticleOutcome> Handle(GetStudioArticleHealth r, CancellationToken ct)
    {
        if (!Enabled || !Identifier(r.ClientId)) return Error(403, "scope_denied");
        using var key = PublicKey(r.ClientId, out var keyId);
        return ArticleOutcome.Ok(new { ok = true, protocol = Protocol, site_label = "Tobe", scopes = r.Scopes,
            draft_configured = await IsAuthor(Author(r.ClientId), ct), publish_enabled = PublishEnabled && key != null,
            approval_mode = key == null ? "unconfigured" : "signed_v1", approval_key_id = key == null ? null : keyId, media_supported = false });
    }

    public async Task<ArticleOutcome> Handle(CreateStudioDraft r, CancellationToken ct)
    {
        if (!Enabled || !Identifier(r.ClientId)) return Error(403, "scope_denied");
        if (!Key(r.Key, "draft-")) return Error(422, "invalid_key");
        ArticleDraftInput input;
        try { input = NormalizeDraft(r.Input); }
        catch (ArgumentException) { return Error(422, "invalid_article_contract_or_html"); }
        var hash = Digest(input);
        var prior = await Owned(r.ClientId).AsNoTracking().SingleOrDefaultAsync(a => a.IntegrationDraftKey == r.Key, ct);
        if (prior != null) return prior.IntegrationRequestHash == hash ? Receipt(prior) : Error(409, "idempotency_key_reused");
        var author = Author(r.ClientId);
        if (author <= 0 || !await IsAuthor(author, ct)) return Error(503, "author_not_configured");
        if (await Owned(r.ClientId).AnyAsync(a => a.IntegrationContentId == input.ContentId && a.IntegrationRevision == input.Revision, ct) ||
            await db.Articles.IgnoreQueryFilters().AnyAsync(a => a.Slug == input.Slug, ct)) return Error(409, "revision_or_slug_exists");
        Article article;
        try { article = ToArticle(input, author); }
        catch (Exception ex) when (ex is DomainException or ArgumentException) { return Error(422, "invalid_article_content"); }
        if (article.Slug != input.Slug) return Error(422, "invalid_slug");
        article.BindIntegration(r.ClientId, r.Key, input.ContentId!, input.Revision, input.IntentId!,
            input.ContentHash!, hash, Snapshot(article), DateTime.UtcNow.Ticks);
        db.Articles.Add(article);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Error(409, "write_conflict_reconcile"); }
        return Receipt(article, 201);
    }

    public async Task<ArticleOutcome> Handle(PublishStudioDraft r, CancellationToken ct)
    {
        if (!Enabled || !Identifier(r.ClientId)) return Error(403, "scope_denied");
        if (r.ArticleId <= 0 || !Key(r.Key, "publish-") || r.Input.ClientId != r.ClientId ||
            !Uri.TryCreate(config["AgentInterface:PublicOrigin"], UriKind.Absolute, out var resourceOrigin) ||
            resourceOrigin.Scheme != "https" || resourceOrigin.AbsolutePath != "/" ||
            r.Resource != new Uri(resourceOrigin, "/mcp/service").AbsoluteUri) return Error(422, "invalid_publish");
        var a = await Owned(r.ClientId).SingleOrDefaultAsync(a => a.Id == r.ArticleId, ct);
        if (a == null || a.IsDeleted) return Error(404, "not_found");
        if (a.IntegrationRevision != r.Input.Revision || a.IntegrationContentHash != r.Input.ContentHash ||
            a.IntegrationSnapshotHash != r.Input.SnapshotHash || a.IntegrationIntentId != r.Input.IntentId ||
            Snapshot(a) != a.IntegrationSnapshotHash || !a.IsActive || a.ArticleTags.Count != 0) return Error(409, "draft_changed");
        var requestHash = Digest(r.Input);
        if (a.IntegrationPublishKey != null)
            return a.IntegrationPublishKey == r.Key && a.IntegrationPublishHash == requestHash
                ? Receipt(a) : Error(409, "already_published");
        if (!PublishEnabled) return Error(403, "publication_disabled");
        if (a.IsPublished || a.AuthorId != Author(r.ClientId) || !await IsAuthor(a.AuthorId ?? 0, ct)) return Error(409, "draft_changed");
        var url = Url(a);
        if (url == null) return Error(503, "public_url_not_configured");
        if (!Verify(a, r, url)) return Error(403, "signed_approval_required");
        if (await Owned(r.ClientId).AnyAsync(x => x.IntegrationPublishKey == r.Key ||
            x.IntegrationApprovalId == r.Input.Approval!.ApprovalId, ct)) return Error(409, "approval_or_key_reused");
        // Verify current key, clock and destination immediately before mutation.
        if (!PublishEnabled || a.AuthorId != Author(r.ClientId) || Url(a) != url || !Verify(a, r, url)) return Error(403, "signed_approval_required");
        a.PublishIntegration(r.Key, r.Input.Approval!.ApprovalId!, requestHash, url);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Error(409, "write_conflict_reconcile"); }
        return Receipt(a);
    }

    public async Task<ArticleOutcome> Handle(GetStudioArticleOperation r, CancellationToken ct)
    {
        if (!Enabled || !Identifier(r.ClientId)) return Error(403, "scope_denied");
        if (!Key(r.Key, "draft-") && !Key(r.Key, "publish-")) return Error(422, "invalid_key");
        var a = await Owned(r.ClientId).AsNoTracking().SingleOrDefaultAsync(x => x.IntegrationDraftKey == r.Key || x.IntegrationPublishKey == r.Key, ct);
        return a == null ? Error(404, "not_found") : Receipt(a);
    }
}
