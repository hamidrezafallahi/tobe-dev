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
    /// <summary>
    /// Secret of the shareable class link (/join/{token}). Anyone signed in who opens it may enter this
    /// session under the usual lock / waiting-room rules. Null = no public link.
    /// </summary>
    public string? PublicJoinToken { get; private set; }

    /// <summary>P081 — recording metadata lifecycle.</summary>
    public RecordingStatus RecordingStatus { get; private set; } = RecordingStatus.None;
    public DateTime? RecordingStartedAt { get; private set; }
    public DateTime? RecordingEndedAt { get; private set; }
    public string? RecordingPath { get; private set; }
    public string? RecordingFailureReason { get; private set; }

    /// <summary>Lesson topic shown on the pre-join card and in the classroom top bar.</summary>
    public string? Topic { get; private set; }
    /// <summary>Index into <see cref="AgendaItems"/> (by sort order) of the step running now; null before the lesson starts.</summary>
    public int? CurrentAgendaIndex { get; private set; }
    public DateTime? AgendaStepStartedAt { get; private set; }

    public ICollection<LiveSessionParticipant> Participants { get; private set; } = new List<LiveSessionParticipant>();
    public ICollection<ChatMessage> ChatMessages { get; private set; } = new List<ChatMessage>();
    public ICollection<LiveSessionAgendaItem> AgendaItems { get; private set; } = new List<LiveSessionAgendaItem>();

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

    /// <summary>Create the public link, or keep the current one so links already shared still work.</summary>
    public string EnablePublicLink(int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is closed.");
        if (PublicJoinToken is null)
        {
            PublicJoinToken = NewPublicToken();
            MarkUpdated(currentUserId);
        }
        return PublicJoinToken;
    }

    /// <summary>Turn the public link off; links already shared stop working.</summary>
    public void DisablePublicLink(int? currentUserId = null)
    {
        if (PublicJoinToken is null)
            return;
        PublicJoinToken = null;
        MarkUpdated(currentUserId);
    }

    public const int PublicTokenLength = 22;

    private static string NewPublicToken() =>
        Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>
    /// P081 — mark the room as being recorded (Pending); the media itself is a <see cref="SessionRecording"/>.
    /// A class can be recorded again after a recording ended, so Available/Failed may start over.
    /// </summary>
    public void StartRecording(int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is closed.");
        if (RecordingStatus == RecordingStatus.Pending)
            throw new DomainException("Recording is already pending.");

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

    public const int TopicMaxLength = 200;
    public const int MaxAgendaSteps = 12;

    /// <summary>Replace the lesson plan. Steps keep their order; the running step is reset when it no longer exists.</summary>
    public void SetAgenda(string? topic, IReadOnlyList<(string Title, int Minutes)> steps, int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is closed.");
        if (steps.Count > MaxAgendaSteps)
            throw new DomainException($"An agenda can have at most {MaxAgendaSteps} steps.");

        Topic = TeacherProfile.Limit(topic, TopicMaxLength, "Topic");
        foreach (var existing in AgendaItems.Where(a => !a.IsDeleted).ToList())
            existing.Delete(currentUserId);

        for (var i = 0; i < steps.Count; i++)
            AgendaItems.Add(LiveSessionAgendaItem.Create(Id, i, steps[i].Title, steps[i].Minutes, currentUserId));

        if (CurrentAgendaIndex is int idx && idx >= steps.Count)
        {
            CurrentAgendaIndex = steps.Count == 0 ? null : steps.Count - 1;
            AgendaStepStartedAt = steps.Count == 0 ? null : DateTime.UtcNow;
        }
        MarkUpdated(currentUserId);
    }

    /// <summary>Move the lesson to a step (null = not started). Restarting the same step resets its clock.</summary>
    public void SetAgendaStep(int? index, int? currentUserId = null)
    {
        if (Status == LiveSessionStatus.Closed)
            throw new DomainException("Session is closed.");
        var count = AgendaItems.Count(a => !a.IsDeleted);
        if (index is int i && (i < 0 || i >= count))
            throw new DomainException("Agenda step is out of range.");
        CurrentAgendaIndex = index;
        AgendaStepStartedAt = index is null ? null : DateTime.UtcNow;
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
        PublicJoinToken = null;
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
