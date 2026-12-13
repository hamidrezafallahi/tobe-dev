using System.Text.Json.Serialization;
using MediatR;

namespace LanguageInstitute.Application.Capabilities.StudioArticles;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ArticleLocalized(
    string? Title, string? Intro, string? Body, string? Conclusion,
    string? Excerpt,
    [property: JsonPropertyName("meta_description")] string? MetaDescription,
    [property: JsonPropertyName("meta_keywords")] string? MetaKeywords);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ArticleTranslations(ArticleLocalized? Fa, ArticleLocalized? En);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ArticleDraftInput(
    string? Protocol, string? Status, string? Slug,
    [property: JsonPropertyName("content_id")] string? ContentId, int Revision,
    [property: JsonPropertyName("intent_id")] string? IntentId,
    [property: JsonPropertyName("content_hash")] string? ContentHash,
    ArticleTranslations? Translations);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ArticleRevisionInput(
    int Revision,
    [property: JsonPropertyName("content_hash")] string? ContentHash,
    [property: JsonPropertyName("snapshot_hash")] string? SnapshotHash,
    [property: JsonPropertyName("intent_id")] string? IntentId,
    [property: JsonPropertyName("client_id")] string? ClientId,
    [property: JsonPropertyName("approval")] SignedArticleApproval? Approval = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SignedArticleApproval(
    [property: JsonPropertyName("key_id")] string? KeyId,
    [property: JsonPropertyName("approval_id")] string? ApprovalId,
    [property: JsonPropertyName("approver_id")] string? ApproverId,
    [property: JsonPropertyName("policy_revision")] int PolicyRevision,
    [property: JsonPropertyName("draft_version")] string? DraftVersion,
    [property: JsonPropertyName("issued_at")] long IssuedAt,
    [property: JsonPropertyName("expires_at")] long ExpiresAt,
    [property: JsonPropertyName("signature")] string? Signature);

public sealed record ArticleOutcome(int StatusCode, object Payload)
{
    public static ArticleOutcome Error(int status, string code) => new(status, new { error = code });
    public static ArticleOutcome Ok(object data) => new(200, data);
}

public sealed record CreateStudioDraft(string ClientId, string Key, ArticleDraftInput Input) : IRequest<ArticleOutcome>;
public sealed record PublishStudioDraft(string ClientId, string Key, int ArticleId, ArticleRevisionInput Input, string Resource) : IRequest<ArticleOutcome>;
public sealed record GetStudioArticleHealth(string ClientId, string[] Scopes) : IRequest<ArticleOutcome>;
public sealed record GetStudioArticleOperation(string ClientId, string Key) : IRequest<ArticleOutcome>;

public sealed record GetOwnedStudioArticle(string ClientId, int ArticleId) : IRequest<ArticleOutcome>;
public sealed record CreateOwnedStudioRevision(string ClientId, string Key, int BaseArticleId, int BaseRevision,
    string BaseSnapshotHash, ArticleDraftInput Input) : IRequest<ArticleOutcome>;
public sealed record PreviewOwnedStudioPublication(string ClientId, int ArticleId) : IRequest<ArticleOutcome>;
public sealed record PublishOwnedStudioRevision(string ClientId, string Key, int ArticleId, ArticleRevisionInput Input,
    string Resource, int? ReplacedArticleId, string? LiveSnapshotHash, string? LiveVersion) : IRequest<ArticleOutcome>;
public sealed record EmergencyUnpublishStudioArticle(int ArticleId, int? DirectorId) : IRequest<ArticleOutcome>;
