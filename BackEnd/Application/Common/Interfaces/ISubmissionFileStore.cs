namespace LanguageInstitute.Application.Common.Interfaces;

public interface ISubmissionFileStore
{
    Task<string> SaveAsync(
        int assignmentId,
        int studentUserId,
        string originalFileName,
        Stream content,
        CancellationToken cancellationToken = default);
}
