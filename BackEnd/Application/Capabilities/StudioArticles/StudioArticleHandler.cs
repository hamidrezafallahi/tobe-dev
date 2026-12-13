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

public sealed class StudioArticleHandler(IUnitOfWork db, IConfiguration config, IStudioArticleWriteScope writes) :
    IRequestHandler<CreateStudioDraft, ArticleOutcome>,
    IRequestHandler<PublishStudioDraft, ArticleOutcome>,
    IRequestHandler<GetStudioArticleHealth, ArticleOutcome>,
    IRequestHandler<GetStudioArticleOperation, ArticleOutcome>,
    IRequestHandler<GetOwnedStudioArticle, ArticleOutcome>,
    IRequestHandler<CreateOwnedStudioRevision, ArticleOutcome>,
    IRequestHandler<PreviewOwnedStudioPublication, ArticleOutcome>,
    IRequestHandler<PublishOwnedStudioRevision, ArticleOutcome>,
    IRequestHandler<EmergencyUnpublishStudioArticle, ArticleOutcome>
{
    public const string Feature = "AgentInterface:StudioArticlesEnabled";
    private bool Flag(string name) => bool.TryParse(config[name], out var enabled) && enabled;
    private bool Enabled => Flag(Feature);
    private bool PublishEnabled => Enabled && Flag("StudioArticles:PublishEnabled");
    private bool Revisions(string client) => Enabled && Identifier(client) && Flag($"StudioArticles:RevisionClients:{client}");
    private bool Lifecycle(string client) => PublishEnabled && Revisions(client) && Flag($"StudioArticles:LifecycleClients:{client}");
    private bool ResourceMatches(string resource) =>
        Uri.TryCreate(config["AgentInterface:PublicOrigin"], UriKind.Absolute, out var origin) &&
        origin.Scheme == "https" && origin.AbsolutePath == "/" && origin.UserInfo.Length == 0 &&
        origin.Query.Length == 0 && origin.Fragment.Length == 0 &&
        resource == new Uri(origin, "/mcp/service").AbsoluteUri;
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
    private static string Status(Article a)
    {
        if (a.IsDeleted || !a.IsActive || a.ArticleTags.Count != 0 || Snapshot(a) != a.IntegrationSnapshotHash)
            return "changed";
        if (a.IntegrationSupersededByArticleId != null)
            return !a.IsPublished && a.IntegrationPublishKey != null && a.IntegrationUnpublishedAt == null &&
                a.Slug == a.IntegrationArchiveSlug() ? "superseded" : "changed";
        if (a.IntegrationUnpublishedAt != null)
            return !a.IsPublished && a.IntegrationPublishKey != null && a.IntegrationUnpublishedBy > 0 &&
                Uri.TryCreate(a.IntegrationPublicUrl, UriKind.Absolute, out var unpublishedUri) &&
                unpublishedUri.Scheme == "https" && unpublishedUri.AbsolutePath == "/articles/" + a.Slug
                ? "unpublished" : "changed";
        if (a.IsPublished)
            return a.IntegrationPublishKey != null && Uri.TryCreate(a.IntegrationPublicUrl, UriKind.Absolute, out var uri) &&
                uri.Scheme == "https" && uri.AbsolutePath == "/articles/" + a.Slug ? "published" : "changed";
        return a.IntegrationPublishKey == null && a.IntegrationImportedSlug == null ? "draft" : "changed";
    }

    private static ArticleOutcome Receipt(Article a, int statusCode = 200)
    {
        var status = Status(a);
        return new(statusCode, new {
            id = N(a.Id), protocol = Protocol, status,
            url = status == "published" ? a.IntegrationPublicUrl : null,
            client_id = a.IntegrationClient, content_id = a.IntegrationContentId, revision = a.IntegrationRevision,
            intent_id = a.IntegrationIntentId, content_hash = a.IntegrationContentHash, snapshot_hash = a.IntegrationSnapshotHash,
            draft_version = a.IntegrationDraftVersion is long v ? N(v) : null,
            external_approval_id = a.IntegrationApprovalId, draft_key = a.IntegrationDraftKey, publish_key = a.IntegrationPublishKey,
            approved_until = (DateTime?)null, published_at = a.PublishedAt is DateTime published ? DateTime.SpecifyKind(published, DateTimeKind.Utc) : (DateTime?)null
        });
    }

    private static bool Matches(Article a, ArticleRevisionInput input) =>
        a.IntegrationClient == input.ClientId && a.IntegrationRevision == input.Revision &&
        a.IntegrationContentHash == input.ContentHash && a.IntegrationSnapshotHash == input.SnapshotHash &&
        a.IntegrationIntentId == input.IntentId;
    private static string LiveVersion(Article a) => N((a.UpdatedAt ?? a.CreatedAt).Ticks);
    private IQueryable<Article> Series(Article a) => Owned(a.IntegrationClient!).Where(x => x.IntegrationContentId == a.IntegrationContentId);
    private async Task<bool> IsLatest(Article a, CancellationToken ct) =>
        !await Series(a).AnyAsync(x => x.IntegrationRevision > a.IntegrationRevision, ct);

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

    public const string LifecycleApprovalProtocol = "content-lifecycle-approval-v1";
    public static byte[] LifecycleMessage(string resource, Article target, string operationKey,
        SignedArticleApproval approval, string destination, Article? live)
        => Encoding.UTF8.GetBytes(string.Join("\n", LifecycleApprovalProtocol,
            Encoding.UTF8.GetString(ApprovalMessage(resource, target, operationKey, approval, destination)),
            live is null ? "none" : N(live.Id), live is null ? "none" : N(live.IntegrationRevision!.Value),
            live?.IntegrationSnapshotHash ?? "none", live is null ? "none" : LiveVersion(live)));

    private bool Verify(Article a, PublishStudioDraft r, string url) =>
        VerifySignature(a, r.Input.Approval, r.ClientId,
            approval => ApprovalMessage(r.Resource, a, r.Key, approval, url));

    private bool VerifySignature(Article a, SignedArticleApproval? approval, string client,
        Func<SignedArticleApproval, byte[]> message)
    {
        using var key = PublicKey(client, out var id);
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
                key.VerifyData(message(approval), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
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
        await using var tx = await writes.BeginAsync(ct);
        var prior = await Owned(r.ClientId).AsNoTracking().SingleOrDefaultAsync(a => a.IntegrationDraftKey == r.Key, ct);
        if (prior != null) return prior.IntegrationRequestHash == hash ? Receipt(prior) : Error(409, "idempotency_key_reused");
        var author = Author(r.ClientId);
        if (author <= 0 || !await IsAuthor(author, ct)) return Error(503, "author_not_configured");
        if (await Owned(r.ClientId).AnyAsync(a => a.IntegrationContentId == input.ContentId, ct) ||
            await db.Articles.IgnoreQueryFilters().AnyAsync(a => a.Slug == input.Slug, ct)) return Error(409, "revision_or_slug_exists");
        Article article;
        try { article = ToArticle(input, author); }
        catch (Exception ex) when (ex is DomainException or ArgumentException) { return Error(422, "invalid_article_content"); }
        if (article.Slug != input.Slug) return Error(422, "invalid_slug");
        if (!Enabled || Author(r.ClientId) != author) return Error(403, "scope_denied");
        article.BindIntegration(r.ClientId, r.Key, input.ContentId!, input.Revision, input.IntentId!,
            input.ContentHash!, hash, Snapshot(article), DateTime.UtcNow.Ticks);
        db.Articles.Add(article);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return Error(409, "write_conflict_reconcile"); }
        return Receipt(article, 201);
    }

    public async Task<ArticleOutcome> Handle(PublishStudioDraft r, CancellationToken ct)
    {
        if (!Enabled || !Identifier(r.ClientId)) return Error(403, "scope_denied");
        if (r.ArticleId <= 0 || !Key(r.Key, "publish-") || r.Input.ClientId != r.ClientId ||
            !ResourceMatches(r.Resource)) return Error(422, "invalid_publish");
        await using var tx = await writes.BeginAsync(ct);
        var a = await Owned(r.ClientId).SingleOrDefaultAsync(a => a.Id == r.ArticleId, ct);
        if (a == null || a.IsDeleted) return Error(404, "not_found");
        if (!Matches(a, r.Input) || Status(a) == "changed") return Error(409, "draft_changed");
        var requestHash = Digest(r.Input);
        if (a.IntegrationPublishKey != null)
            return a.IntegrationPublishKey == r.Key && a.IntegrationPublishHash == requestHash
                ? Receipt(a) : Error(409, "already_published");
        if (!PublishEnabled) return Error(403, "publication_disabled");
        if (Key(a.IntegrationDraftKey, "revision-") || !await IsLatest(a, ct) ||
            await Series(a).AnyAsync(x => x.Id != a.Id && x.IntegrationPublishKey != null, ct))
            return Error(409, "revision_lifecycle_required");
        if (a.IsPublished || a.AuthorId != Author(r.ClientId) || !await IsAuthor(a.AuthorId ?? 0, ct)) return Error(409, "draft_changed");
        var url = Url(a);
        if (url == null) return Error(503, "public_url_not_configured");
        if (!Verify(a, r, url)) return Error(403, "signed_approval_required");
        if (await Owned(r.ClientId).AnyAsync(x => x.IntegrationPublishKey == r.Key ||
            x.IntegrationApprovalId == r.Input.Approval!.ApprovalId, ct)) return Error(409, "approval_or_key_reused");
        // Verify current key, clock and destination immediately before mutation.
        if (!PublishEnabled || !ResourceMatches(r.Resource) || a.AuthorId != Author(r.ClientId) || Url(a) != url || !Verify(a, r, url)) return Error(403, "signed_approval_required");
        a.PublishIntegration(r.Key, r.Input.Approval!.ApprovalId!, requestHash, url);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return Error(409, "write_conflict_reconcile"); }
        return Receipt(a);
    }

    public async Task<ArticleOutcome> Handle(GetStudioArticleOperation r, CancellationToken ct)
    {
        if (!Enabled || !Identifier(r.ClientId)) return Error(403, "scope_denied");
        if (!Key(r.Key, "draft-") && !Key(r.Key, "publish-") && !Key(r.Key, "revision-") && !Key(r.Key, "replace-")) return Error(422, "invalid_key");
        var a = await Owned(r.ClientId).AsNoTracking().SingleOrDefaultAsync(x => x.IntegrationDraftKey == r.Key || x.IntegrationPublishKey == r.Key, ct);
        return a == null ? Error(404, "not_found") : Receipt(a);
    }

    public async Task<ArticleOutcome> Handle(GetOwnedStudioArticle r, CancellationToken ct)
    {
        if (!Revisions(r.ClientId)) return Error(403, "revision_management_disabled");
        if (r.ArticleId <= 0) return Error(422, "invalid_article_id");
        var a = await Owned(r.ClientId).AsNoTracking().SingleOrDefaultAsync(x => x.Id == r.ArticleId, ct);
        return a == null ? Error(404, "not_found") : Receipt(a);
    }

    public async Task<ArticleOutcome> Handle(CreateOwnedStudioRevision r, CancellationToken ct)
    {
        if (!Revisions(r.ClientId)) return Error(403, "revision_management_disabled");
        if (!Key(r.Key, "revision-") || r.BaseArticleId <= 0 || r.BaseRevision <= 0 ||
            r.BaseRevision == int.MaxValue || !Hash(r.BaseSnapshotHash) || r.Input == null)
            return Error(422, "invalid_revision_contract");
        ArticleDraftInput input;
        try { input = NormalizeDraft(r.Input); }
        catch (ArgumentException) { return Error(422, "invalid_article_contract_or_html"); }
        if (input.Revision != r.BaseRevision + 1) return Error(422, "invalid_revision_sequence");
        var requestHash = Digest(new { r.BaseArticleId, r.BaseRevision, r.BaseSnapshotHash, input });
        await using var tx = await writes.BeginAsync(ct);
        var prior = await Owned(r.ClientId).AsNoTracking().SingleOrDefaultAsync(a => a.IntegrationDraftKey == r.Key, ct);
        if (prior != null) return prior.IntegrationRequestHash == requestHash ? Receipt(prior) : Error(409, "idempotency_key_reused");
        var source = await Owned(r.ClientId).SingleOrDefaultAsync(a => a.Id == r.BaseArticleId, ct);
        if (source == null) return Error(404, "not_found");
        if (source.IntegrationRevision != r.BaseRevision || source.IntegrationSnapshotHash != r.BaseSnapshotHash ||
            source.IntegrationContentId != input.ContentId || Status(source) is not ("draft" or "published") ||
            !await IsLatest(source, ct)) return Error(409, "base_revision_changed");
        if (await Series(source).AnyAsync(x => x.IntegrationIntentId == input.IntentId, ct))
            return Error(409, "revision_intent_reused");
        var author = Author(r.ClientId);
        if (author <= 0 || source.AuthorId != author || !await IsAuthor(author, ct)) return Error(403, "author_not_configured");
        if (await db.Articles.IgnoreQueryFilters().AnyAsync(a => a.Slug == input.Slug, ct))
            return Error(409, "slug_exists");
        Article article;
        try { article = ToArticle(input, author); }
        catch (Exception ex) when (ex is DomainException or ArgumentException) { return Error(422, "invalid_article_content"); }
        if (!Revisions(r.ClientId) || Author(r.ClientId) != author) return Error(403, "revision_management_disabled");
        article.BindIntegration(r.ClientId, r.Key, input.ContentId!, input.Revision, input.IntentId!,
            input.ContentHash!, requestHash, Snapshot(article), DateTime.UtcNow.Ticks);
        db.Articles.Add(article);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return Error(409, "write_conflict_reconcile"); }
        return Receipt(article, 201);
    }

    private sealed record PublicationPlan(Article Target, Article? Live, string Destination);
    private async Task<(ArticleOutcome? Error, PublicationPlan? Plan)> Plan(string client, int id, bool tracked, CancellationToken ct)
    {
        if (!Lifecycle(client)) return (Error(403, "revision_lifecycle_disabled"), null);
        var query = Owned(client);
        if (!tracked) query = query.AsNoTracking();
        var target = await query.SingleOrDefaultAsync(a => a.Id == id, ct);
        if (target == null) return (Error(404, "not_found"), null);
        if (!Key(target.IntegrationDraftKey, "revision-") || Status(target) != "draft" || !await IsLatest(target, ct))
            return (Error(409, "revision_changed"), null);
        var series = Series(target);
        var liveIds = await series.Where(x => x.IsPublished && !x.IsDeleted).Select(x => x.Id).Take(2).ToListAsync(ct);
        if (liveIds.Count > 1) return (Error(409, "multiple_live_revisions"), null);
        Article? live = null;
        if (liveIds.Count == 1)
        {
            live = await query.SingleAsync(a => a.Id == liveIds[0], ct);
            if (live.IntegrationRevision >= target.IntegrationRevision || Status(live) != "published")
                return (Error(409, "live_revision_changed"), null);
        }
        else if (await series.AnyAsync(x => x.IntegrationPublishKey != null, ct))
            return (Error(409, "previously_unpublished_requires_review"), null);
        var author = Author(client);
        if (author <= 0 || target.AuthorId != author || (live != null && live.AuthorId != author) || !await IsAuthor(author, ct))
            return (Error(403, "author_not_configured"), null);
        var destination = Url(live ?? target);
        if (destination == null || (live != null && destination != live.IntegrationPublicUrl))
            return (Error(409, "publication_destination_changed"), null);
        return (null, new PublicationPlan(target, live, destination));
    }

    public async Task<ArticleOutcome> Handle(PreviewOwnedStudioPublication r, CancellationToken ct)
    {
        if (!Identifier(r.ClientId) || r.ArticleId <= 0) return Error(422, "invalid_lifecycle_input");
        var (error, plan) = await Plan(r.ClientId, r.ArticleId, false, ct);
        if (error != null) return error;
        var live = plan!.Live;
        return ArticleOutcome.Ok(new { receipt = Receipt(plan.Target).Payload, destination = plan.Destination,
            replaced_article_id = live?.Id, live_revision = live?.IntegrationRevision,
            live_snapshot_hash = live?.IntegrationSnapshotHash, live_version = live == null ? null : LiveVersion(live),
            approval_protocol = LifecycleApprovalProtocol });
    }

    public async Task<ArticleOutcome> Handle(PublishOwnedStudioRevision r, CancellationToken ct)
    {
        if (!Lifecycle(r.ClientId)) return Error(403, "revision_lifecycle_disabled");
        if (!Key(r.Key, "replace-") || r.ArticleId <= 0 || r.Input == null || r.Input.ClientId != r.ClientId ||
            !ResourceMatches(r.Resource) || (r.ReplacedArticleId.HasValue
                ? r.ReplacedArticleId <= 0 || !Hash(r.LiveSnapshotHash) || r.LiveVersion is not { Length: > 0 and <= 20 } ||
                    !long.TryParse(r.LiveVersion, NumberStyles.None, CultureInfo.InvariantCulture, out _)
                : r.LiveSnapshotHash != null || r.LiveVersion != null)) return Error(422, "invalid_lifecycle_input");
        if (r.Input.Approval == null) return Error(403, "signed_approval_required");
        var requestHash = Digest(r);
        await using var tx = await writes.BeginAsync(ct);
        var prior = await Owned(r.ClientId).SingleOrDefaultAsync(a => a.IntegrationPublishKey == r.Key, ct);
        if (prior != null) return prior.Id == r.ArticleId && prior.IntegrationPublishHash == requestHash
            ? Receipt(prior) : Error(409, "idempotency_key_reused");
        var (error, plan) = await Plan(r.ClientId, r.ArticleId, true, ct);
        if (error != null) return error;
        var target = plan!.Target;
        var live = plan.Live;
        if (!Matches(target, r.Input) || r.ReplacedArticleId != live?.Id ||
            r.LiveSnapshotHash != live?.IntegrationSnapshotHash ||
            r.LiveVersion != (live == null ? null : LiveVersion(live)))
            return Error(409, "publication_plan_changed");
        if (!VerifySignature(target, r.Input.Approval, r.ClientId,
            approval => LifecycleMessage(r.Resource, target, r.Key, approval, plan.Destination, live)))
            return Error(403, "invalid_signed_approval");
        if (await Owned(r.ClientId).AnyAsync(a => a.IntegrationApprovalId == r.Input.Approval.ApprovalId, ct))
            return Error(409, "approval_already_used");
        if (live != null)
        {
            var retiredSlug = live.IntegrationArchiveSlug();
            if (await db.Articles.IgnoreQueryFilters().AnyAsync(a => a.Slug == retiredSlug, ct))
                return Error(409, "archive_slug_conflict");
        }
        if (!Lifecycle(r.ClientId) || Author(r.ClientId) != target.AuthorId || !ResourceMatches(r.Resource) ||
            Url(live ?? target) != plan.Destination || !VerifySignature(target, r.Input.Approval, r.ClientId,
                approval => LifecycleMessage(r.Resource, target, r.Key, approval, plan.Destination, live)))
            return Error(403, "invalid_signed_approval");
        var slug = live?.Slug ?? target.Slug;
        try
        {
            if (live != null)
            {
                live.SupersedeIntegration(target.Id);
                // Unique slug is released first. Both writes are in the same DB transaction.
                await db.SaveChangesAsync(ct);
            }
            target.PublishIntegrationRevision(r.Key, r.Input.Approval.ApprovalId!, requestHash, plan.Destination, live?.Id, slug);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException) { return Error(409, "write_conflict_reconcile"); }
        return Receipt(target);
    }

    public async Task<ArticleOutcome> Handle(EmergencyUnpublishStudioArticle r, CancellationToken ct)
    {
        if (r.ArticleId <= 0 || r.DirectorId is null or <= 0) return Error(403, "director_required");
        await using var tx = await writes.BeginAsync(ct);
        if (!await db.Users.AnyAsync(u => u.Id == r.DirectorId && u.IsActive && !u.IsDeleted &&
            !u.MustChangePassword && u.Role.Name == "Director" && u.Role.IsActive && !u.Role.IsDeleted, ct))
            return Error(403, "director_required");
        var a = await db.Articles.IgnoreQueryFilters().Include(x => x.ArticleTags)
            .SingleOrDefaultAsync(x => x.Id == r.ArticleId && x.IntegrationClient != null && !x.IsDeleted, ct);
        if (a == null) return Error(404, "not_found");
        if (a.IntegrationUnpublishedAt != null && !a.IsPublished) return ArticleOutcome.Ok(new { unpublished = true });
        if (!a.IsPublished || a.IntegrationPublishKey == null || a.IntegrationSupersededByArticleId != null)
            return Error(409, "not_live");
        a.EmergencyUnpublishIntegration(r.DirectorId.Value);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return Error(409, "write_conflict_reconcile"); }
        return ArticleOutcome.Ok(new { unpublished = true });
    }
}
