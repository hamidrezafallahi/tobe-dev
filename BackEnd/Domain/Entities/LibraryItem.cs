using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

public class LibraryItem : BaseEntity
{
    private LibraryItem() { }

    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public MediaType MediaType { get; private set; }
    public string FilePath { get; private set; } = string.Empty;
    public string MimeType { get; private set; } = string.Empty;
    public int UploadedByUserId { get; private set; }
    public User UploadedBy { get; private set; } = null!;

    /// <summary>Public items can be opened by anyone from the site library; others stay class-only.</summary>
    public bool IsPublic { get; private set; }
    /// <summary>Optional CEFR level label shown on the library card.</summary>
    public string? Level { get; private set; }

    public const int PlaybackPathMaxLength = 500;

    /// <summary>
    /// Audio/video: a copy every browser plays (H.264/AAC MP4 or MP3), made in the background with ffmpeg.
    /// Null when the original already plays everywhere (or is not converted yet); players then get the original.
    /// </summary>
    public string? PlaybackPath { get; private set; }
    public string? PlaybackMimeType { get; private set; }
    public PlaybackStatus PlaybackStatus { get; private set; }

    public bool IsPlayableMedia => MediaType is MediaType.Audio or MediaType.Video;

    public void StartPlaybackConversion()
    {
        PlaybackStatus = PlaybackStatus.Converting;
        MarkUpdated();
    }

    /// <summary><paramref name="path"/> null = the original plays everywhere as it is.</summary>
    public void SetPlaybackReady(string? path, string? mimeType)
    {
        if (path is { Length: > PlaybackPathMaxLength })
            throw new DomainException("Playback path is too long.");
        PlaybackPath = string.IsNullOrWhiteSpace(path) ? null : path;
        PlaybackMimeType = PlaybackPath is null ? null : mimeType;
        PlaybackStatus = PlaybackStatus.Ready;
        MarkUpdated();
    }

    public void SetPlaybackFailed()
    {
        PlaybackPath = null;
        PlaybackMimeType = null;
        PlaybackStatus = PlaybackStatus.Failed;
        MarkUpdated();
    }

    /// <summary>The converter stopped mid-way (restart) or is not installed: look at it again later.</summary>
    public void ResetPlaybackCheck()
    {
        PlaybackStatus = PlaybackStatus.Unchecked;
        MarkUpdated();
    }

    public ICollection<ClassMaterial> ClassMaterials { get; private set; } = new List<ClassMaterial>();

    public static LibraryItem Create(
        string title,
        MediaType mediaType,
        string filePath,
        string mimeType,
        int uploadedByUserId,
        string? description = null,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Title is required.");
        if (string.IsNullOrWhiteSpace(filePath))
            throw new DomainException("File path is required.");
        if (string.IsNullOrWhiteSpace(mimeType))
            throw new DomainException("Mime type is required.");
        if (uploadedByUserId <= 0)
            throw new DomainException("Uploader is required.");

        var item = new LibraryItem
        {
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            MediaType = mediaType,
            FilePath = filePath.Trim(),
            MimeType = mimeType.Trim(),
            UploadedByUserId = uploadedByUserId
        };
        item.MarkCreated(currentUserId ?? uploadedByUserId);
        return item;
    }

    public void SetVisibility(bool isPublic, string? level, int? currentUserId = null)
    {
        IsPublic = isPublic;
        Level = string.IsNullOrWhiteSpace(level) ? null : CefrLevels.Normalize(level);
        MarkUpdated(currentUserId);
    }
}
