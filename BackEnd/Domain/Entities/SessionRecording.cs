using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// One recording of a live session: the teacher's own view of the room (the class tab plus everyone's voices),
/// captured in the teacher's browser and uploaded in parts while the class runs, so a closed tab keeps what
/// reached the server. A session can have several (stop, then record again).
/// </summary>
public class SessionRecording : BaseEntity
{
    public const int MimeTypeMaxLength = 40;
    public const int FilePathMaxLength = 300;
    public const int FailureReasonMaxLength = 300;
    /// <summary>Upper bound for one file: about four hours at the recorder's bitrate.</summary>
    public const long MaxSizeBytes = 8L * 1024 * 1024 * 1024;
    public const int MaxDurationSeconds = 6 * 60 * 60;

    private SessionRecording() { }

    public int LiveSessionId { get; private set; }
    public LiveSession LiveSession { get; private set; } = null!;
    public int StartedByUserId { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? EndedAt { get; private set; }
    /// <summary>Pending while recording; Available once finished with data; Failed when nothing arrived.</summary>
    public RecordingStatus Status { get; private set; }
    /// <summary>Path under the recordings folder (not under wwwroot: recordings are served only after an access check).</summary>
    public string FilePath { get; private set; } = string.Empty;
    /// <summary>Container type without codecs: video/webm or video/mp4.</summary>
    public string MimeType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public int ChunkCount { get; private set; }
    public int DurationSeconds { get; private set; }
    /// <summary>Why it failed, or for an Available one why it may be incomplete.</summary>
    public string? FailureReason { get; private set; }

    public static SessionRecording Start(int liveSessionId, int startedByUserId, string mimeType, string filePath)
    {
        if (liveSessionId <= 0)
            throw new DomainException("Live session is required.");
        if (startedByUserId <= 0)
            throw new DomainException("User is required.");
        if (mimeType is not ("video/webm" or "video/mp4"))
            throw new DomainException("Recording type must be video/webm or video/mp4.");
        if (string.IsNullOrWhiteSpace(filePath) || filePath.Length > FilePathMaxLength)
            throw new DomainException("Recording path is invalid.");

        var recording = new SessionRecording
        {
            LiveSessionId = liveSessionId,
            StartedByUserId = startedByUserId,
            StartedAt = DateTime.UtcNow,
            Status = RecordingStatus.Pending,
            FilePath = filePath,
            MimeType = mimeType
        };
        recording.MarkCreated(startedByUserId);
        return recording;
    }

    /// <summary>A part reached the file; <paramref name="sizeBytes"/> is the file's length after it.</summary>
    public void AddChunk(long sizeBytes, int? currentUserId = null)
    {
        if (Status != RecordingStatus.Pending)
            throw new DomainException("Recording has ended.");
        if (sizeBytes > MaxSizeBytes)
            throw new DomainException("Recording is too large.");
        SizeBytes = Math.Max(SizeBytes, sizeBytes);
        ChunkCount++;
        MarkUpdated(currentUserId);
    }

    /// <summary>
    /// End the recording with what was uploaded: Available when the file has data (with <paramref name="note"/>
    /// when the recorder reported a problem), otherwise Failed.
    /// </summary>
    public void Finish(long sizeBytes, int durationSeconds, string? note = null, int? currentUserId = null)
    {
        if (Status != RecordingStatus.Pending)
            throw new DomainException("Recording has ended.");
        EndedAt = DateTime.UtcNow;
        SizeBytes = Math.Max(SizeBytes, sizeBytes);
        var elapsed = (int)Math.Round((EndedAt.Value - StartedAt).TotalSeconds);
        DurationSeconds = Math.Clamp(durationSeconds > 0 ? durationSeconds : elapsed, 0, MaxDurationSeconds);
        Status = SizeBytes > 0 ? RecordingStatus.Available : RecordingStatus.Failed;
        FailureReason = Limit(note) ?? (SizeBytes > 0 ? null : "Nothing was recorded.");
        MarkUpdated(currentUserId);
    }

    /// <summary>
    /// The recorder went away without finishing (tab closed, browser crashed, class ended): keep what reached
    /// the server; the length is the time until the last part arrived.
    /// </summary>
    public void FinishAbandoned(long sizeBytes, string reason, int? currentUserId = null)
    {
        var lastPartAt = UpdatedAt ?? StartedAt;
        Finish(sizeBytes, (int)Math.Round((lastPartAt - StartedAt).TotalSeconds), reason, currentUserId);
    }

    private static string? Limit(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        return trimmed.Length > FailureReasonMaxLength ? trimmed[..FailureReasonMaxLength] : trimmed;
    }
}
