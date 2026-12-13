using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using LanguageInstitute.Domain.Entities;

namespace LanguageInstitute.Application.Capabilities.StudioArticles;

/// <summary>Strict XML-compatible HTML subset, rejected rather than silently sanitized.
/// The Tobe storefront renders Markdown; accepted HTML is converted deterministically to Markdown.</summary>
public static partial class ArticleValidation
{
    public const string Protocol = "content-article-v2";
    private static readonly HashSet<string> Tags = new(StringComparer.Ordinal)
    { "p", "h2", "h3", "h4", "ul", "ol", "li", "strong", "em", "b", "i", "blockquote", "br", "a" };

    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
    [GeneratedRegex(@"\A[A-Za-z0-9._:-]{1,128}\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
    [GeneratedRegex(@"\A[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex HashPattern();
    [GeneratedRegex(@"\A/(?:articles|programs|grammar|teachers)/[A-Za-z0-9_-]+(?:/[A-Za-z0-9_-]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex LinkPattern();

    public static bool Identifier(string? value) => value is not null && IdPattern().IsMatch(value);
    public static bool Hash(string? value) => value is not null && HashPattern().IsMatch(value);
    public static bool Key(string? key, string prefix) => Identifier(key) && key!.StartsWith(prefix, StringComparison.Ordinal) && key.Length > prefix.Length;
    public static string Digest(object value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value))).ToLowerInvariant();

    public static string StrictHtml(string? value, int max)
    {
        value = (value ?? "").Trim();
        if (value.Length > max) throw new ArgumentException("HTML length exceeds limit.");
        try
        {
            using var reader = XmlReader.Create(new StringReader("<root>" + value + "</root>"),
                new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = max + 13 });
            var root = XElement.Load(reader, LoadOptions.PreserveWhitespace);
            foreach (var node in root.DescendantNodes())
            {
                if (node.GetType() == typeof(XText)) continue;
                if (node is not XElement e || e.Name.Namespace != XNamespace.None || !Tags.Contains(e.Name.LocalName))
                    throw new ArgumentException("Unsupported HTML element.");
                if (e.Ancestors().Take(33).Count() > 32) throw new ArgumentException("HTML depth exceeds limit.");
                var attrs = e.Attributes().ToArray();
                if (e.Name.LocalName == "a")
                {
                    if (attrs.Length != 1 || attrs[0].Name != "href" || !LinkPattern().IsMatch(attrs[0].Value))
                        throw new ArgumentException("Only local Tobe content links are allowed.");
                }
                else if (attrs.Length != 0) throw new ArgumentException("HTML attributes are not allowed.");
                if (e.Name.LocalName == "br" && e.Nodes().Any()) throw new ArgumentException("Invalid br element.");
            }
            // Serialize text through the XML writer (XText.ToString alone would return raw text).
            var wrapped = root.ToString(SaveOptions.DisableFormatting);
            var result = wrapped == "<root />" ? "" : wrapped[6..^7];
            if (result.Length > max) throw new ArgumentException("Normalized HTML length exceeds limit.");
            return result;
        }
        catch (XmlException) { throw new ArgumentException("Use well-formed HTML fragments."); }
    }

    private static string Plain(string? value, int max)
    {
        var s = (value ?? "").Trim();
        if (s.Length > max || s.Contains('<') || s.Contains('>') || s.Any(char.IsControl))
            throw new ArgumentException("Invalid plain-text field.");
        return s;
    }

    private static ArticleLocalized Normalize(ArticleLocalized? value) => new(
        Plain(value?.Title, 200), StrictHtml(value?.Intro, 1000), StrictHtml(value?.Body, 60000),
        StrictHtml(value?.Conclusion, 2000), Plain(value?.Excerpt, 160),
        Plain(value?.MetaDescription, 160), Plain(value?.MetaKeywords, 250));

    public static ArticleDraftInput NormalizeDraft(ArticleDraftInput input)
    {
        if (input.Protocol != Protocol || input.Status != "draft" || input.Revision <= 0 ||
            !Identifier(input.ContentId) || !Identifier(input.IntentId) || !Hash(input.ContentHash) ||
            input.Slug is null || input.Slug.Length > 200 || !SlugPattern().IsMatch(input.Slug) ||
            input.Translations?.Fa is null)
            throw new ArgumentException("Invalid draft contract.");
        var fa = Normalize(input.Translations.Fa);
        var en = input.Translations.En is null ? null : Normalize(input.Translations.En);
        if (string.IsNullOrEmpty(fa.Title) || (en is not null && (string.IsNullOrEmpty(en.Title) || string.IsNullOrEmpty(en.Body))))
            throw new ArgumentException("Missing locale title or body.");
        return input with { Translations = new ArticleTranslations(fa, en) };
    }

    // Existing storefront renderer escapes raw HTML. Convert the accepted XML subset to its Markdown syntax.
    private static string Markdown(string? html)
    {
        if (string.IsNullOrEmpty(html)) return "";
        var root = XElement.Parse("<root>" + html + "</root>", LoadOptions.PreserveWhitespace);
        string Render(XNode node)
        {
            if (node is XText t) return t.Value;
            var e = (XElement)node;
            var body = string.Concat(e.Nodes().Select(Render));
            return e.Name.LocalName switch
            {
                "p" => "\n\n" + body.Trim() + "\n\n",
                "h2" => "\n\n## " + body.Trim() + "\n\n",
                "h3" or "h4" => "\n\n### " + body.Trim() + "\n\n",
                "ul" or "ol" => "\n\n" + string.Join("\n", e.Elements("li").Select((li, i) =>
                    (e.Name.LocalName == "ol" ? (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ". " : "- ") +
                    string.Concat(li.Nodes().Select(Render)).Trim().Replace("\n", " "))) + "\n\n",
                "strong" or "b" => "**" + body + "**",
                "em" or "i" => "*" + body + "*",
                "blockquote" => "\n\n> " + body.Trim().Replace("\n", "\n> ") + "\n\n",
                "br" => "\n",
                "a" => "[" + body + "](" + e.Attribute("href")!.Value + ")",
                _ => body
            };
        }
        var markdown = string.Concat(root.Nodes().Select(Render)).Trim();
        // HTML text must not introduce Markdown links that bypass the accepted local-link policy.
        foreach (Match link in Regex.Matches(markdown, @"\]\(([^)\s]+)\)"))
            if (!LinkPattern().IsMatch(link.Groups[1].Value))
                throw new ArgumentException("Only local Tobe content links are allowed.");
        return markdown;
    }

    public static Article ToArticle(ArticleDraftInput input, int author)
    {
        var fa = input.Translations!.Fa!;
        var en = input.Translations.En;
        return Article.Create(new ArticleContent(fa.Title, Markdown(fa.Intro), Markdown(fa.Body), Markdown(fa.Conclusion),
            fa.Excerpt, fa.MetaDescription, fa.MetaKeywords, en?.Title, Markdown(en?.Intro), Markdown(en?.Body),
            Markdown(en?.Conclusion), en?.Excerpt, en?.MetaDescription, en?.MetaKeywords, input.Slug, null, author, false), author);
    }

    public static string Snapshot(Article a) => Digest(new {
        a.TitleFa, a.IntroFa, a.ContentFa, a.ConclusionFa, a.ExcerptFa, a.MetaDescriptionFa, a.MetaKeywordsFa,
        a.TitleEn, a.IntroEn, a.ContentEn, a.ConclusionEn, a.ExcerptEn, a.MetaDescriptionEn, a.MetaKeywordsEn,
        Slug = a.IntegrationImportedSlug ?? a.Slug, a.AuthorId, a.ThumbnailFile
    });
}
