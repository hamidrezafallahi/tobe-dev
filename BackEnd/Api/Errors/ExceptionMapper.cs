using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Infrastructure.Persistence;

namespace Api;

/// <summary>
/// Decides what an uncaught exception means for the caller, for HTTP requests and hub calls alike. Exception text
/// reaches the caller only for exceptions that exist to carry a user-facing sentence; everything else gets a fixed
/// sentence and the details stay in the log.
/// </summary>
internal static class ExceptionMapper
{
    public static ServiceResponse Map(Exception exception) => exception switch
    {
        DomainException ex => ServiceResponse.Failed(ex.Message),
        BackupFailedException ex => ServiceResponse.Failed(ex.Message, ex.StatusCode),
        BadHttpRequestException ex => ForRequestProblem(ex.StatusCode),
        // Reading a multipart body past its limit, or a body that is not what its Content-Type says.
        InvalidDataException ex => ForRequestProblem(ex.Message.Contains("limit", StringComparison.OrdinalIgnoreCase) ? StatusCodes.Status413PayloadTooLarge : StatusCodes.Status400BadRequest),
        FileNotFoundException or DirectoryNotFoundException => ServiceResponse.Failed("The file is missing on the server.", 404),
        IOException or UnauthorizedAccessException => ServiceResponse.Failed("The server could not read or save the file.", 500),
        // An outside service (LiveKit, SMS, mail) that did not answer in time.
        HttpRequestException or TimeoutException or OperationCanceledException => ApiErrors.ForStatus(StatusCodes.Status503ServiceUnavailable),
        _ => FromDatabase(exception)
    };

    /// <summary>Whether the failure is the server's fault, which needs a stack trace in the error log.</summary>
    public static bool IsUnexpected(ServiceResponse failure) => failure.StatusCode >= 500;

    private static ServiceResponse FromDatabase(Exception exception) =>
        DatabaseErrorMapper.Map(exception) is { } failure
            ? ServiceResponse.Failed(failure.Message, failure.StatusCode)
            : ApiErrors.ForStatus(StatusCodes.Status500InternalServerError);

    private static ServiceResponse ForRequestProblem(int statusCode) =>
        ApiErrors.ForStatus(statusCode is >= 400 and < 500 ? statusCode : StatusCodes.Status400BadRequest);
}
