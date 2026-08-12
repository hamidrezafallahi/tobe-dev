using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class ClassEnrollment : BaseEntity
{
    private ClassEnrollment() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public int StudentUserId { get; private set; }
    public User Student { get; private set; } = null!;

    public static ClassEnrollment Create(int classId, int studentUserId, int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (studentUserId <= 0)
            throw new DomainException("Student is required.");

        var enrollment = new ClassEnrollment
        {
            ClassId = classId,
            StudentUserId = studentUserId
        };
        enrollment.MarkCreated(currentUserId);
        return enrollment;
    }
}
