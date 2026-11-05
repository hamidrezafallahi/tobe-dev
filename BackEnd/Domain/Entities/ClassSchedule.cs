using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class ClassSchedule : BaseEntity
{
    private ClassSchedule() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public DayOfWeek DayOfWeek { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public string? RoomOrOnlineNote { get; private set; }
    public string? RecurringDescription { get; private set; }

    public static ClassSchedule Create(
        int classId,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        string? roomOrOnlineNote = null,
        string? recurringDescription = null,
        int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (endTime <= startTime)
            throw new DomainException("End time must be after start time.");

        var schedule = new ClassSchedule
        {
            ClassId = classId,
            DayOfWeek = dayOfWeek,
            StartTime = startTime,
            EndTime = endTime,
            RoomOrOnlineNote = string.IsNullOrWhiteSpace(roomOrOnlineNote) ? null : roomOrOnlineNote.Trim(),
            RecurringDescription = string.IsNullOrWhiteSpace(recurringDescription) ? null : recurringDescription.Trim()
        };
        schedule.MarkCreated(currentUserId);
        return schedule;
    }

    public void Update(
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        string? roomOrOnlineNote,
        string? recurringDescription,
        int? currentUserId = null)
    {
        if (endTime <= startTime)
            throw new DomainException("End time must be after start time.");

        DayOfWeek = dayOfWeek;
        StartTime = startTime;
        EndTime = endTime;
        RoomOrOnlineNote = string.IsNullOrWhiteSpace(roomOrOnlineNote) ? null : roomOrOnlineNote.Trim();
        RecurringDescription = string.IsNullOrWhiteSpace(recurringDescription) ? null : recurringDescription.Trim();
        MarkUpdated(currentUserId);
    }

    public void ClearPlace(int? currentUserId = null)
    {
        RoomOrOnlineNote = null;
        MarkUpdated(currentUserId);
    }
}
