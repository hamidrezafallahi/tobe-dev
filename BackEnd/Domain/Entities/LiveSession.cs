using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

public class LiveSession : BaseEntity
{
    public const int DefaultMaxParticipants = 10;

    private LiveSession() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public int TeacherUserId { get; private set; }
    public User Teacher { get; private set; } = null!;
    public LiveSessionStatus Status { get; private set; } = LiveSessionStatus.Open;
    public DateTime StartedAt { get; private set; }
    public DateTime? EndedAt { get; private set; }
    public int MaxParticipants { get; private set; } = DefaultMaxParticipants;
    public string RoomCode { get; private set; } = string.Empty;

    public ICollection<LiveSessionParticipant> Participants { get; private set; } = new List<LiveSessionParticipant>();
    public ICollection<ChatMessage> ChatMessages { get; private set; } = new List<ChatMessage>();

    public static LiveSession Create(int classId, int teacherUserId, int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (teacherUserId <= 0)
            throw new DomainException("Teacher is required.");

        var session = new LiveSession
        {
            ClassId = classId,
            TeacherUserId = teacherUserId,
            Status = LiveSessionStatus.Open,
            StartedAt = DateTime.UtcNow,
            MaxParticipants = DefaultMaxParticipants,
            RoomCode = Guid.NewGuid().ToString("N")[..10]
        };
        session.MarkCreated(currentUserId ?? teacherUserId);
        return session;
    }

    public void Close(int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is already closed.");

        Status = LiveSessionStatus.Closed;
        EndedAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }
}
