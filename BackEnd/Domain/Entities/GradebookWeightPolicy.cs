using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.6 — stored gradebook weights per Course or Class (P043).</summary>
public class GradebookWeightPolicy : BaseEntity
{
    private GradebookWeightPolicy() { }

    public int? ClassId { get; private set; }
    public CourseClass? Class { get; private set; }
    public int? CourseId { get; private set; }
    /// <summary>Immutable historical scope in the final Program schema; never an operational Course reference.</summary>
    public int? ArchivedCourseId { get; private set; }
    public Course? Course { get; private set; }
    public int AttendancePercent { get; private set; }
    public int HomeworkPercent { get; private set; }
    public int QuizzesPercent { get; private set; }

    public static GradebookWeightPolicy ForClass(
        int classId,
        int attendancePercent,
        int homeworkPercent,
        int quizzesPercent,
        int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        EnsureValid(attendancePercent, homeworkPercent, quizzesPercent);
        var row = new GradebookWeightPolicy
        {
            ClassId = classId,
            AttendancePercent = attendancePercent,
            HomeworkPercent = homeworkPercent,
            QuizzesPercent = quizzesPercent
        };
        row.MarkCreated(currentUserId);
        return row;
    }

    public static GradebookWeightPolicy ForCourse(
        int courseId,
        int attendancePercent,
        int homeworkPercent,
        int quizzesPercent,
        int? currentUserId = null)
    {
        if (courseId <= 0)
            throw new DomainException("Course is required.");
        EnsureValid(attendancePercent, homeworkPercent, quizzesPercent);
        var row = new GradebookWeightPolicy
        {
            CourseId = courseId,
            AttendancePercent = attendancePercent,
            HomeworkPercent = homeworkPercent,
            QuizzesPercent = quizzesPercent
        };
        row.MarkCreated(currentUserId);
        return row;
    }

    public void Update(
        int attendancePercent,
        int homeworkPercent,
        int quizzesPercent,
        int? currentUserId = null)
    {
        if (ArchivedCourseId.HasValue) throw new DomainException("Historical grade weights are immutable.");
        EnsureValid(attendancePercent, homeworkPercent, quizzesPercent);
        AttendancePercent = attendancePercent;
        HomeworkPercent = homeworkPercent;
        QuizzesPercent = quizzesPercent;
        MarkUpdated(currentUserId);
    }

    public static void EnsureValid(int attendancePercent, int homeworkPercent, int quizzesPercent)
    {
        if (attendancePercent < 0 || homeworkPercent < 0 || quizzesPercent < 0)
            throw new DomainException("Weights cannot be negative.");
        if (attendancePercent + homeworkPercent + quizzesPercent != 100)
            throw new DomainException("Weights must sum to 100.");
    }
}
