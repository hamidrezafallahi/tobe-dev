namespace LanguageInstitute.Application.Common.Interfaces;

/// <summary>
/// A backup or restore that failed for a reason the director can act on. The message is a fixed sentence and goes
/// to the user; tool output and paths stay in the server log, where the backup service wrote them.
/// </summary>
public sealed class BackupFailedException(string message, int statusCode = 400, Exception? inner = null)
    : Exception(message, inner)
{
    public int StatusCode { get; } = statusCode;
}
