using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using Common;

namespace Api;

/// <summary>Builds and writes the failure envelope, so every way out of the API answers in the same shape.</summary>
internal static class ApiErrors
{
    private const int TraceIdLength = 12;

    private static readonly JsonSerializerOptions HubJson = new(JsonSerializerDefaults.Web)
    {
        // The readable sentence stays searchable in the message the SignalR client receives.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// The id shown to the user and written next to the failure in the log: the start of the request's W3C trace id,
    /// short enough to read over the phone and still unique among this institute's requests.
    /// </summary>
    public static string TraceIdOf(HttpContext context)
    {
        var traceId = Activity.Current?.TraceId.ToHexString();
        return traceId is null ? context.TraceIdentifier : traceId[..TraceIdLength];
    }

    /// <summary>For hub calls: they share one HTTP request, so each failure gets an id of its own.</summary>
    public static string NewTraceId() => ActivityTraceId.CreateRandom().ToHexString()[..TraceIdLength];

    /// <summary>A failure known only by its status, such as a refused token or a missing route.</summary>
    public static ServiceResponse ForStatus(int statusCode)
    {
        var code = ErrorCatalog.CodeForStatus(statusCode);
        var failure = ServiceResponse.Failed(EnglishFor(code), statusCode);
        failure.Code = code;
        return failure;
    }

    /// <summary>The key and trace id every failure leaves the API with.</summary>
    public static void Stamp(ServiceResponse failure, string traceId)
    {
        ErrorCatalog.Describe(failure);
        failure.TraceId ??= traceId;
    }

    public static Task WriteAsync(HttpContext context, ServiceResponse failure, CancellationToken cancellationToken = default)
    {
        Stamp(failure, TraceIdOf(context));
        context.Response.StatusCode = failure.StatusCode;
        return context.Response.WriteAsJsonAsync(failure, cancellationToken);
    }

    /// <summary>The text of a HubException: the envelope as JSON, which SignalR hands to the client as the message.</summary>
    public static string ToHubMessage(ServiceResponse failure) => JsonSerializer.Serialize(failure, HubJson);

    private static string EnglishFor(string code) => code switch
    {
        ErrorCodes.BadRequest => "The request is not valid.",
        ErrorCodes.Unauthorized => "Sign in to continue.",
        ErrorCodes.Forbidden => "You do not have access to this.",
        ErrorCodes.NotFound => "Not found.",
        ErrorCodes.MethodNotAllowed => "This action is not allowed here.",
        ErrorCodes.RequestTimeout => "The request took too long.",
        ErrorCodes.Conflict => "This conflicts with the current state.",
        ErrorCodes.PayloadTooLarge => "The file or request is too large.",
        ErrorCodes.UnsupportedMediaType => "This content type is not supported.",
        ErrorCodes.TooManyRequests => "Too many requests.",
        ErrorCodes.ServiceUnavailable => "The service is not available right now.",
        _ => "An unexpected error occurred."
    };
}
