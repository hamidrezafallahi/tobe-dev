namespace LanguageInstitute.Application.Common.Interfaces;

/// <summary>
/// Class recordings on disk, outside wwwroot (nginx serves /uploads publicly; recordings are streamed only after
/// an access check). Paths given and returned are relative to the recordings folder.
/// </summary>
public interface IRecordingFileStore
{
    /// <summary>Creates an empty file for a new recording and returns its relative path.</summary>
    string Create(int sessionId, string extension);

    /// <summary>
    /// Writes <paramref name="content"/> at <paramref name="offset"/> and returns the file length after it.
    /// Sending a part again at the same offset (a retry) rewrites the same bytes. Null when
    /// <paramref name="offset"/> is past the end, i.e. an earlier part is missing.
    /// </summary>
    Task<long?> WriteAtAsync(string relativePath, long offset, Stream content, CancellationToken cancellationToken = default);

    long Length(string relativePath);

    /// <summary>Full path for streaming; null when the file is gone or the path leaves the folder.</summary>
    string? FullPath(string relativePath);

    void Delete(string relativePath);
}
