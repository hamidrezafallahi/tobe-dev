using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class ClassMaterial : BaseEntity
{
    private ClassMaterial() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public int LibraryItemId { get; private set; }
    public LibraryItem LibraryItem { get; private set; } = null!;

    public static ClassMaterial Create(int classId, int libraryItemId, int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (libraryItemId <= 0)
            throw new DomainException("Library item is required.");

        var material = new ClassMaterial
        {
            ClassId = classId,
            LibraryItemId = libraryItemId
        };
        material.MarkCreated(currentUserId);
        return material;
    }
}
