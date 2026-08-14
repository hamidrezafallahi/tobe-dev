using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

public class CourseClass : BaseEntity
{
    private CourseClass() { }

    public string Title { get; private set; } = string.Empty;
    public string Level { get; private set; } = string.Empty;
    public int Capacity { get; private set; } = 10;
    public int? TeacherUserId { get; private set; }
    public User? Teacher { get; private set; }
    public int TermId { get; private set; }
    public AcademicTerm Term { get; private set; } = null!;
    public int? CourseId { get; private set; }
    public Course? Course { get; private set; }

    public ICollection<ClassEnrollment> Enrollments { get; private set; } = new List<ClassEnrollment>();
    public ICollection<ClassSchedule> Schedules { get; private set; } = new List<ClassSchedule>();
    public ICollection<ClassSessionOccurrence> Occurrences { get; private set; } = new List<ClassSessionOccurrence>();
    public ICollection<ClassMaterial> Materials { get; private set; } = new List<ClassMaterial>();
    public ICollection<ClassModule> Modules { get; private set; } = new List<ClassModule>();
    public ICollection<ClassAssignment> Assignments { get; private set; } = new List<ClassAssignment>();
    public ICollection<ClassQuiz> Quizzes { get; private set; } = new List<ClassQuiz>();
    public ICollection<LiveSession> LiveSessions { get; private set; } = new List<LiveSession>();
    public ICollection<ClassAnnouncement> Announcements { get; private set; } = new List<ClassAnnouncement>();
    public ICollection<WaitlistEntry> WaitlistEntries { get; private set; } = new List<WaitlistEntry>();

    public static CourseClass Create(
        string title,
        string level,
        int termId,
        int? teacherUserId = null,
        int capacity = 10,
        int? currentUserId = null,
        int? courseId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Class title is required.");
        if (termId <= 0)
            throw new DomainException("Term is required.");
        if (capacity < 1 || capacity > 10)
            throw new DomainException("Class capacity must be between 1 and 10.");
        if (courseId is <= 0)
            throw new DomainException("Course is invalid.");

        var courseClass = new CourseClass
        {
            Title = title.Trim(),
            Level = CefrLevels.Normalize(level),
            TermId = termId,
            Capacity = capacity,
            TeacherUserId = teacherUserId,
            CourseId = courseId
        };
        courseClass.MarkCreated(currentUserId);
        return courseClass;
    }

    public static CourseClass CreateFromCourse(
        Course course,
        int termId,
        int? teacherUserId = null,
        int? currentUserId = null,
        string? titleOverride = null,
        int? capacityOverride = null)
    {
        if (course is null)
            throw new DomainException("Course is required.");
        if (!course.IsActive)
            throw new DomainException("Cannot create a class from an inactive course.");

        var title = string.IsNullOrWhiteSpace(titleOverride) ? course.Name : titleOverride.Trim();
        return Create(
            title,
            course.LevelCode,
            termId,
            teacherUserId,
            capacityOverride ?? course.DefaultCapacity,
            currentUserId,
            course.Id);
    }

    public void Update(string title, string level, int termId, int? teacherUserId, int capacity, bool isActive, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Class title is required.");
        if (termId <= 0)
            throw new DomainException("Term is required.");
        if (capacity < 1 || capacity > 10)
            throw new DomainException("Class capacity must be between 1 and 10.");

        Title = title.Trim();
        Level = CefrLevels.Normalize(level);
        TermId = termId;
        TeacherUserId = teacherUserId;
        Capacity = capacity;
        SetActive(isActive, currentUserId);
        MarkUpdated(currentUserId);
    }
}
