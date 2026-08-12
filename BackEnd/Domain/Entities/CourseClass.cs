using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class CourseClass : BaseEntity
{
    private CourseClass() { }

    public string Title { get; private set; } = string.Empty;
    public string Level { get; private set; } = string.Empty;
    public int Capacity { get; private set; } = 10;
    public int? TeacherUserId { get; private set; }
    public User? Teacher { get; private set; }

    public ICollection<ClassEnrollment> Enrollments { get; private set; } = new List<ClassEnrollment>();
    public ICollection<ClassSchedule> Schedules { get; private set; } = new List<ClassSchedule>();
    public ICollection<ClassMaterial> Materials { get; private set; } = new List<ClassMaterial>();
    public ICollection<LiveSession> LiveSessions { get; private set; } = new List<LiveSession>();

    public static CourseClass Create(
        string title,
        string level,
        int? teacherUserId = null,
        int capacity = 10,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Class title is required.");
        if (string.IsNullOrWhiteSpace(level))
            throw new DomainException("Class level is required.");
        if (capacity < 1 || capacity > 10)
            throw new DomainException("Class capacity must be between 1 and 10.");

        var courseClass = new CourseClass
        {
            Title = title.Trim(),
            Level = level.Trim(),
            Capacity = capacity,
            TeacherUserId = teacherUserId
        };
        courseClass.MarkCreated(currentUserId);
        return courseClass;
    }

    public void Update(string title, string level, int? teacherUserId, int capacity, bool isActive, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Class title is required.");
        if (string.IsNullOrWhiteSpace(level))
            throw new DomainException("Class level is required.");
        if (capacity < 1 || capacity > 10)
            throw new DomainException("Class capacity must be between 1 and 10.");

        Title = title.Trim();
        Level = level.Trim();
        TeacherUserId = teacherUserId;
        Capacity = capacity;
        SetActive(isActive, currentUserId);
        MarkUpdated(currentUserId);
    }
}
