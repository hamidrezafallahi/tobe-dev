using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.5 — library, grammar, or external link inside a class module (P034/P049).</summary>
public class ClassModuleItem : BaseEntity
{
    private ClassModuleItem() { }

    public int ModuleId { get; private set; }
    public ClassModule Module { get; private set; } = null!;
    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public ModuleContentType ContentType { get; private set; }
    public int? LibraryItemId { get; private set; }
    public LibraryItem? LibraryItem { get; private set; }
    public int? GrammarLessonId { get; private set; }
    public GrammarLesson? GrammarLesson { get; private set; }
    public string? Title { get; private set; }
    public string? Url { get; private set; }
    public int SortOrder { get; private set; }

    public const int TitleMaxLength = 200;
    public const int UrlMaxLength = 2048;

    public static ClassModuleItem CreateLibrary(
        int moduleId,
        int classId,
        int libraryItemId,
        int sortOrder,
        int? currentUserId = null)
    {
        if (moduleId <= 0)
            throw new DomainException("Module is required.");
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (libraryItemId <= 0)
            throw new DomainException("Library item is required.");
        if (sortOrder <= 0)
            throw new DomainException("Sort order must be positive.");

        var item = new ClassModuleItem
        {
            ModuleId = moduleId,
            ClassId = classId,
            ContentType = ModuleContentType.Library,
            LibraryItemId = libraryItemId,
            SortOrder = sortOrder
        };
        item.MarkCreated(currentUserId);
        return item;
    }

    public static ClassModuleItem CreateGrammar(
        int moduleId,
        int classId,
        int grammarLessonId,
        int sortOrder,
        int? currentUserId = null)
    {
        if (moduleId <= 0)
            throw new DomainException("Module is required.");
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (grammarLessonId <= 0)
            throw new DomainException("Grammar lesson is required.");
        if (sortOrder <= 0)
            throw new DomainException("Sort order must be positive.");

        var item = new ClassModuleItem
        {
            ModuleId = moduleId,
            ClassId = classId,
            ContentType = ModuleContentType.Grammar,
            GrammarLessonId = grammarLessonId,
            SortOrder = sortOrder
        };
        item.MarkCreated(currentUserId);
        return item;
    }

    public static ClassModuleItem CreateExternalLink(
        int moduleId,
        int classId,
        string title,
        string url,
        int sortOrder,
        int? currentUserId = null)
    {
        if (moduleId <= 0)
            throw new DomainException("Module is required.");
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (sortOrder <= 0)
            throw new DomainException("Sort order must be positive.");

        var trimmedTitle = (title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(trimmedTitle))
            throw new DomainException("Title is required.");
        if (trimmedTitle.Length > TitleMaxLength)
            throw new DomainException($"Title cannot exceed {TitleMaxLength} characters.");
        if (!TryNormalizeHttpUrl(url, out var normalized, out var urlError))
            throw new DomainException(urlError);

        var item = new ClassModuleItem
        {
            ModuleId = moduleId,
            ClassId = classId,
            ContentType = ModuleContentType.ExternalLink,
            Title = trimmedTitle,
            Url = normalized,
            SortOrder = sortOrder
        };
        item.MarkCreated(currentUserId);
        return item;
    }

    internal static bool TryNormalizeHttpUrl(string? url, out string normalized, out string error)
    {
        normalized = "";
        error = "";
        if (string.IsNullOrWhiteSpace(url))
        {
            error = "URL is required.";
            return false;
        }

        var trimmed = url.Trim();
        if (trimmed.Length > UrlMaxLength)
        {
            error = $"URL cannot exceed {UrlMaxLength} characters.";
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrWhiteSpace(uri.Host))
        {
            error = "Only http and https URLs are allowed.";
            return false;
        }

        normalized = uri.AbsoluteUri;
        return true;
    }

    public void SetSortOrder(int sortOrder, int? currentUserId = null)
    {
        if (sortOrder <= 0)
            throw new DomainException("Sort order must be positive.");
        SortOrder = sortOrder;
        MarkUpdated(currentUserId);
    }
}
