using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.5 — learning path unit inside a class (P033).</summary>
public class ClassModule : BaseEntity
{
    public const int TitleMaxLength = 200;

    private ClassModule() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public string Title { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }
    public bool IsPublished { get; private set; }
    public ICollection<ClassModuleItem> Items { get; private set; } = new List<ClassModuleItem>();

    public static ClassModule Create(int classId, string title, int sortOrder, int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Module title is required.");
        if (title.Trim().Length > TitleMaxLength)
            throw new DomainException("Module title is too long.");
        if (sortOrder <= 0)
            throw new DomainException("Sort order must be positive.");

        var module = new ClassModule
        {
            ClassId = classId,
            Title = title.Trim(),
            SortOrder = sortOrder,
            IsPublished = false
        };
        module.MarkCreated(currentUserId);
        return module;
    }

    public void Update(string title, bool? isPublished, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Module title is required.");
        if (title.Trim().Length > TitleMaxLength)
            throw new DomainException("Module title is too long.");

        Title = title.Trim();
        if (isPublished is bool published)
            IsPublished = published;
        MarkUpdated(currentUserId);
    }

    public void SetSortOrder(int sortOrder, int? currentUserId = null)
    {
        if (sortOrder <= 0)
            throw new DomainException("Sort order must be positive.");
        SortOrder = sortOrder;
        MarkUpdated(currentUserId);
    }
}
