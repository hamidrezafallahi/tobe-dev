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
    /// <summary>P072 — when true, only teacher/director may join.</summary>
    public bool LockJoin { get; private set; }
    /// <summary>P074 — when true, students wait for teacher admit before entering the room.</summary>
    public bool WaitingRoomEnabled { get; private set; }

    /// <summary>P081 — recording metadata lifecycle.</summary>
    public RecordingStatus RecordingStatus { get; private set; } = RecordingStatus.None;
    public DateTime? RecordingStartedAt { get; private set; }
    public DateTime? RecordingEndedAt { get; private set; }
    public string? RecordingPath { get; private set; }
    public string? RecordingFailureReason { get; private set; }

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
            RoomCode = Guid.NewGuid().ToString("N")[..10],
            LockJoin = false,
            WaitingRoomEnabled = false,
            RecordingStatus = RecordingStatus.None
        };
        session.MarkCreated(currentUserId ?? teacherUserId);
        return session;
    }

    public void SetLockJoin(bool locked, int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is closed.");
        LockJoin = locked;
        MarkUpdated(currentUserId);
    }

    /// <summary>P072 — unlock join and clear kick bans so previously kicked users may return.</summary>
    public void UnlockJoin(int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is closed.");
        LockJoin = false;
        foreach (var p in Participants.Where(p => p.IsKicked))
            p.ClearKick(currentUserId);
        MarkUpdated(currentUserId);
    }

    /// <summary>P074 — toggle waiting room; disabling auto-admits everyone still waiting.</summary>
    public void SetWaitingRoom(bool enabled, int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is closed.");
        WaitingRoomEnabled = enabled;
        if (!enabled)
        {
            foreach (var p in Participants.Where(p => p.IsPresent && !p.IsAdmitted))
                p.Admit(currentUserId);
        }
        MarkUpdated(currentUserId);
    }

    /// <summary>P081 — mark recording started (metadata Pending; no media capture here).</summary>
    public void StartRecording(int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is closed.");
        if (RecordingStatus == RecordingStatus.Pending)
            throw new DomainException("Recording is already pending.");
        if (RecordingStatus == RecordingStatus.Available)
            throw new DomainException("Recording already available for this session.");

        RecordingStatus = RecordingStatus.Pending;
        RecordingStartedAt = DateTime.UtcNow;
        RecordingEndedAt = null;
        RecordingPath = null;
        RecordingFailureReason = null;
        MarkUpdated(currentUserId);
    }

    /// <summary>P081 — finalize as Available with storage path metadata.</summary>
    public void CompleteRecording(string path, int? currentUserId = null)
    {
        if (RecordingStatus != RecordingStatus.Pending)
            throw new DomainException("Recording is not pending.");
        var normalized = NormalizePath(path);
        if (normalized is null)
            throw new DomainException("Recording path is required when marking Available.");

        RecordingStatus = RecordingStatus.Available;
        RecordingEndedAt = DateTime.UtcNow;
        RecordingPath = normalized;
        RecordingFailureReason = null;
        MarkUpdated(currentUserId);
    }

    /// <summary>P081 — finalize as Failed.</summary>
    public void FailRecording(string? reason = null, int? currentUserId = null)
    {
        if (RecordingStatus != RecordingStatus.Pending)
            throw new DomainException("Recording is not pending.");

        RecordingStatus = RecordingStatus.Failed;
        RecordingEndedAt = DateTime.UtcNow;
        RecordingPath = null;
        RecordingFailureReason = NormalizeOptional(reason) ?? "Recording failed.";
        MarkUpdated(currentUserId);
    }

    public void Close(int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is already closed.");

        if (RecordingStatus == RecordingStatus.Pending)
            FailRecording("Session closed before recording finalized.", currentUserId);

        Status = LiveSessionStatus.Closed;
        EndedAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }

    private static string? NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        var trimmed = path.Trim();
        if (trimmed.Length > 500)
            throw new DomainException("Recording path is too long.");
        return trimmed;
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
