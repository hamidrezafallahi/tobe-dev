using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

public class CourseClass : BaseEntity
{
    public const int MaxCapacity = 10;

    private CourseClass() { }

    public string Title { get; private set; } = string.Empty;
    public string Level { get; private set; } = string.Empty;
    public int Capacity { get; private set; } = MaxCapacity;
    public ClassDeliveryMode DeliveryMode { get; private set; } = ClassDeliveryMode.Online;
    public ClassFormat Format { get; private set; } = ClassFormat.Group;
    public int? TeacherUserId { get; private set; }
    public User? Teacher { get; private set; }
    public int TermId { get; private set; }
    public AcademicTerm Term { get; private set; } = null!;
    // Transitional direct association; nullable for pre-catalog free classes.
    public int? ProgramId { get; private set; }
    public AcademicProgram? Program { get; private set; }
    public int? PlannedSessionCount { get; private set; }
    public int? SessionDurationMinutes { get; private set; }
    public string? SyllabusSummary { get; private set; }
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

    /// <summary>Seats a class of this format may have.</summary>
    public static (int Min, int Max) CapacityRange(ClassFormat format) => format switch
    {
        ClassFormat.Private => (1, 1),
        ClassFormat.SemiPrivate => (2, 4),
        _ => (1, MaxCapacity)
    };

    public static CourseClass Create(
        string title,
        string level,
        int termId,
        int? teacherUserId = null,
        int capacity = MaxCapacity,
        int? currentUserId = null,
        int? courseId = null,
        ClassDeliveryMode deliveryMode = ClassDeliveryMode.Online,
        ClassFormat format = ClassFormat.Group,
        int? programId = null,
        int? plannedSessionCount = null,
        int? sessionDurationMinutes = null,
        string? syllabusSummary = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Class title is required.");
        if (termId <= 0)
            throw new DomainException("Term is required.");
        EnsureCapacity(format, capacity);
        if (courseId is <= 0)
            throw new DomainException("Course is invalid.");
        if (programId is <= 0)
            throw new DomainException("Program is invalid.");
        if (programId.HasValue && !courseId.HasValue && (!plannedSessionCount.HasValue || !sessionDurationMinutes.HasValue))
            throw new DomainException("Direct program classes require a planned session count and duration.");
        ValidateSessionPlan(plannedSessionCount, sessionDurationMinutes);

        var courseClass = new CourseClass
        {
            Title = title.Trim(),
            Level = CefrLevels.Normalize(level),
            TermId = termId,
            Capacity = capacity,
            DeliveryMode = deliveryMode,
            Format = format,
            TeacherUserId = teacherUserId,
            CourseId = courseId,
            ProgramId = programId,
            PlannedSessionCount = plannedSessionCount,
            SessionDurationMinutes = sessionDurationMinutes,
            SyllabusSummary = NormalizeSyllabus(syllabusSummary)
        };
        courseClass.MarkCreated(currentUserId);
        return courseClass;
    }

    /// <summary>Canonical factory for a new class in the Program/Class architecture.
    /// The older Create/CreateFromCourse factories remain for compatibility and migration rehearsal.</summary>
    public static CourseClass CreateForProgram(
        AcademicProgram program, string title, string level, int termId, int plannedSessionCount,
        int sessionDurationMinutes, int? teacherUserId = null, int capacity = MaxCapacity,
        int? currentUserId = null, ClassDeliveryMode deliveryMode = ClassDeliveryMode.Online,
        ClassFormat format = ClassFormat.Group, string? syllabusSummary = null)
    {
        if (program is null || program.Id <= 0 || !program.IsActive || program.IsDeleted)
            throw new DomainException("Active program not found.");
        return Create(title, level, termId, teacherUserId, capacity, currentUserId,
            deliveryMode: deliveryMode, format: format, programId: program.Id,
            plannedSessionCount: plannedSessionCount, sessionDurationMinutes: sessionDurationMinutes,
            syllabusSummary: syllabusSummary);
    }

    public static CourseClass CreateFromCourse(
        Course course,
        int termId,
        int? teacherUserId = null,
        int? currentUserId = null,
        string? titleOverride = null,
        int? capacityOverride = null,
        ClassDeliveryMode deliveryMode = ClassDeliveryMode.Online,
        ClassFormat format = ClassFormat.Group)
    {
        if (course is null)
            throw new DomainException("Course is required.");
        if (!course.IsActive)
            throw new DomainException("Cannot create a class from an inactive course.");

        var title = string.IsNullOrWhiteSpace(titleOverride) ? course.Name : titleOverride.Trim();
        // A course's default is sized for a group; a smaller format takes what fits.
        var (min, max) = CapacityRange(format);
        return Create(
            title,
            course.LevelCode,
            termId,
            teacherUserId,
            capacityOverride ?? Math.Clamp(course.DefaultCapacity, min, max),
            currentUserId,
            course.Id,
            deliveryMode,
            format,
            course.ProgramId,
            course.DefaultSessionCount,
            course.DefaultDurationMinutes,
            course.SyllabusSummary);
    }

    /// <summary>A null delivery mode or format keeps the current one. Lowering the capacity needs Enrollments loaded.</summary>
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

    /// <summary>
    /// Omitted values retain the existing plan. Existing catalog ownership is immutable
    /// until billing and public-catalog cutover; previously unassigned classes may be assigned.
    /// </summary>
    public void UpdateSessionPlan(int? programId, int? plannedSessionCount, int? sessionDurationMinutes,
        int? currentUserId = null)
    {
        if (programId is <= 0)
            throw new DomainException("Program is invalid.");
        if (programId.HasValue && programId != ProgramId && (ProgramId.HasValue || CourseId.HasValue))
            throw new DomainException("Cannot change an existing class program before catalog migration.");
        var nextProgram = programId ?? ProgramId;
        var nextCount = plannedSessionCount ?? PlannedSessionCount;
        var nextDuration = sessionDurationMinutes ?? SessionDurationMinutes;
        ValidateSessionPlan(nextCount, nextDuration);
        if (nextProgram.HasValue && !CourseId.HasValue && (!nextCount.HasValue || !nextDuration.HasValue))
            throw new DomainException("Direct program classes require a planned session count and duration.");

        ProgramId = nextProgram;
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

    private static string? NormalizeSyllabus(string? value)
    {
        if (value is null)
            return null;
        if (value.Length > 2000)
            throw new DomainException("Class syllabus cannot exceed 2000 characters.");
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static void ValidateSessionPlan(int? plannedSessionCount, int? sessionDurationMinutes)
    {
        if (plannedSessionCount is < 1)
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
