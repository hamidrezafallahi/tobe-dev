using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>Final educational class. Every class belongs to exactly one Course.</summary>
public class Class : BaseEntity
{
    public const int MaxCapacity = 10;

    private Class() { }

    public int CourseId { get; private set; }
    public Course Course { get; private set; } = null!;
    public string Title { get; private set; } = string.Empty;
    public string Level { get; private set; } = string.Empty;
    public int Capacity { get; private set; } = MaxCapacity;
    public int PlannedSessionCount { get; private set; }
    public int SessionDurationMinutes { get; private set; }
    public ClassDeliveryMode DeliveryMode { get; private set; } = ClassDeliveryMode.Online;
    public ClassFormat Format { get; private set; } = ClassFormat.Group;
    public int? TeacherUserId { get; private set; }
    public User? Teacher { get; private set; }
    public int TermId { get; private set; }
    public AcademicTerm Term { get; private set; } = null!;
    public string? SyllabusSummary { get; private set; }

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

    public static (int Min, int Max) CapacityRange(ClassFormat format) => format switch
    {
        ClassFormat.Private => (1, 1),
        ClassFormat.SemiPrivate => (2, 4),
        _ => (1, MaxCapacity)
    };

    public static Class Create(
        int courseId,
        string title,
        string level,
        int termId,
        int plannedSessionCount,
        int sessionDurationMinutes,
        int? teacherUserId = null,
        int capacity = MaxCapacity,
        int? currentUserId = null,
        ClassDeliveryMode deliveryMode = ClassDeliveryMode.Online,
        ClassFormat format = ClassFormat.Group,
        string? syllabusSummary = null)
    {
        Validate(courseId, title, level, termId, plannedSessionCount, sessionDurationMinutes,
            teacherUserId, capacity, deliveryMode, format, syllabusSummary);
        var cls = new Class
        {
            CourseId = courseId,
            Title = title.Trim(),
            Level = CefrLevels.Normalize(level),
            TermId = termId,
            Capacity = capacity,
            PlannedSessionCount = plannedSessionCount,
            SessionDurationMinutes = sessionDurationMinutes,
            DeliveryMode = deliveryMode,
            Format = format,
            TeacherUserId = teacherUserId,
            SyllabusSummary = NormalizeSyllabus(syllabusSummary)
        };
        cls.MarkCreated(currentUserId);
        return cls;
    }

    public static Class Create(
        Course course,
        string title,
        string level,
        int termId,
        int plannedSessionCount,
        int sessionDurationMinutes,
        int? teacherUserId = null,
        int capacity = MaxCapacity,
        int? currentUserId = null,
        ClassDeliveryMode deliveryMode = ClassDeliveryMode.Online,
        ClassFormat format = ClassFormat.Group,
        string? syllabusSummary = null)
    {
        if (course is null || course.Id <= 0 || !course.IsActive || course.IsDeleted)
            throw new DomainException("Active course not found.");
        return Create(course.Id, title, level, termId, plannedSessionCount, sessionDurationMinutes,
            teacherUserId, capacity, currentUserId, deliveryMode, format, syllabusSummary);
    }

    public void Update(
        string title,
        string level,
        int termId,
        int? teacherUserId,
        int capacity,
        bool isActive,
        int? currentUserId = null,
        ClassDeliveryMode? deliveryMode = null,
        ClassFormat? format = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Class title is required.");
        if (termId <= 0)
            throw new DomainException("Term is required.");
        var newFormat = format ?? Format;
        EnsureCapacity(newFormat, capacity);
        if (capacity < Capacity)
        {
            var active = Enrollments.Count(e => e.CountsTowardCapacity);
            if (capacity < active)
                throw new DomainException($"This class has {active} active students, more than a capacity of {capacity}.");
        }

        Title = title.Trim();
        Level = CefrLevels.Normalize(level);
        TermId = termId;
        TeacherUserId = teacherUserId;
        Capacity = capacity;
        DeliveryMode = deliveryMode ?? DeliveryMode;
        Format = newFormat;
        SetActive(isActive, currentUserId);
        MarkUpdated(currentUserId);
    }

    public void UpdateSessionPlan(int? plannedSessionCount, int? sessionDurationMinutes, int? currentUserId = null)
    {
        var nextCount = plannedSessionCount ?? PlannedSessionCount;
        var nextDuration = sessionDurationMinutes ?? SessionDurationMinutes;
        ValidateSessionPlan(nextCount, nextDuration);
        var existingOccurrences = Occurrences.Count(o => o.Status != OccurrenceStatus.Cancelled);
        if (existingOccurrences > nextCount)
            throw new DomainException("Planned sessions cannot be fewer than existing non-cancelled sessions.");
        PlannedSessionCount = nextCount;
        SessionDurationMinutes = nextDuration;
        MarkUpdated(currentUserId);
    }

    /// <summary>Null is an omitted update; a blank string explicitly clears the class syllabus.</summary>
    public void UpdateSyllabus(string? syllabusSummary, int? currentUserId = null)
    {
        if (syllabusSummary is null)
            return;
        SyllabusSummary = NormalizeSyllabus(syllabusSummary);
        MarkUpdated(currentUserId);
    }

    private static void Validate(
        int courseId,
        string title,
        string level,
        int termId,
        int plannedSessionCount,
        int sessionDurationMinutes,
        int? teacherUserId,
        int capacity,
        ClassDeliveryMode deliveryMode,
        ClassFormat format,
        string? syllabusSummary)
    {
        if (courseId <= 0) throw new DomainException("Course is required.");
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("Class title is required.");
        if (string.IsNullOrWhiteSpace(level)) throw new DomainException("Class level is required.");
        if (termId <= 0) throw new DomainException("Term is required.");
        var (min, max) = CapacityRange(format);
        if (capacity < min || capacity > max)
            throw new DomainException(min == max
                ? $"{format} class capacity must be {min}."
                : $"{format} class capacity must be between {min} and {max}.");
        ValidateSessionPlan(plannedSessionCount, sessionDurationMinutes);
        _ = deliveryMode;
        _ = teacherUserId;
        if (syllabusSummary?.Length > 2000)
            throw new DomainException("Class syllabus cannot exceed 2000 characters.");
    }

    private static string? NormalizeSyllabus(string? value)
    {
        if (value is null) return null;
        if (value.Length > 2000)
            throw new DomainException("Class syllabus cannot exceed 2000 characters.");
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static void ValidateSessionPlan(int plannedSessionCount, int sessionDurationMinutes)
    {
        if (plannedSessionCount < 1)
            throw new DomainException("Planned session count must be at least 1.");
        if (sessionDurationMinutes is < 15 or > 240)
            throw new DomainException("Session duration must be between 15 and 240 minutes.");
    }

    private static void EnsureCapacity(ClassFormat format, int capacity)
    {
        var (min, max) = CapacityRange(format);
        if (capacity < min || capacity > max)
            throw new DomainException(min == max
                ? $"{format} class capacity must be {min}."
                : $"{format} class capacity must be between {min} and {max}.");
    }
}
