using System.Globalization;
using System.Text.RegularExpressions;

namespace Common;

/// <summary>Failures that do not come from a handler's own sentence.</summary>
public static class ErrorCodes
{
    public const string BadRequest = "bad_request";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string RequestTimeout = "request_timeout";
    public const string Conflict = "conflict";
    public const string PayloadTooLarge = "payload_too_large";
    public const string UnsupportedMediaType = "unsupported_media_type";
    public const string TooManyRequests = "too_many_requests";
    public const string Unexpected = "unexpected";
    public const string ServiceUnavailable = "service_unavailable";
    public const string ValidationFailed = "validation_failed";
    public const string InvalidRequest = "invalid_request";

    /// <summary>Rule names in <see cref="FieldError"/>; each has a sentence in the frontend dictionary.</summary>
    public static class Rules
    {
        public const string Required = "required";
        public const string TooLong = "too_long";
        public const string TooShort = "too_short";
        public const string OutOfRange = "out_of_range";
        public const string Invalid = "invalid";
    }
}

/// <summary>
/// Turns a failure's English sentence into the stable key the frontend translates, the way gettext uses the
/// source text as its id: numbers become placeholders and travel in args, so "Title cannot exceed 200 characters."
/// is the key title_cannot_exceed_n_characters with n = 200. Write new sentences in English and add their key to
/// FrontEnd/lib/i18n/dict/errors.ts; without it the visitor sees only a general message.
/// </summary>
public static partial class ErrorCatalog
{
    [GeneratedRegex(@"(?<![\w#.\-])\d+(?:\.\d+)?(?!\w)", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NotKeyText();

    /// <summary>The key and placeholder values of a failure's sentence; a sentence with no latin words has no key.</summary>
    public static (string? Code, IReadOnlyDictionary<string, object>? Args) KeyOf(string? message)
    {
        if (string.IsNullOrWhiteSpace(message) || message.Any(c => c > 0x7F && char.IsLetter(c)))
            return (null, null);

        var args = new Dictionary<string, object>();
        var template = Number().Replace(message, match =>
        {
            args[args.Count == 0 ? "n" : $"n{args.Count + 1}"] = NumberOf(match.Value);
            return "n";
        });
        var code = NotKeyText().Replace(template.ToLowerInvariant(), "_").Trim('_');
        return code.Length == 0 ? (null, null) : (code, args.Count == 0 ? null : args);
    }

    /// <summary>The key for a failure with no sentence of its own.</summary>
    public static string CodeForStatus(int statusCode) => statusCode switch
    {
        400 => ErrorCodes.BadRequest,
        401 => ErrorCodes.Unauthorized,
        403 => ErrorCodes.Forbidden,
        404 => ErrorCodes.NotFound,
        405 => ErrorCodes.MethodNotAllowed,
        408 => ErrorCodes.RequestTimeout,
        409 => ErrorCodes.Conflict,
        413 => ErrorCodes.PayloadTooLarge,
        415 => ErrorCodes.UnsupportedMediaType,
        429 => ErrorCodes.TooManyRequests,
        502 or 503 or 504 => ErrorCodes.ServiceUnavailable,
        >= 500 => ErrorCodes.Unexpected,
        _ => ErrorCodes.BadRequest
    };

    /// <summary>Fills in the key of a failure that does not carry one yet.</summary>
    public static void Describe(ServiceResponse failure)
    {
        if (failure.Code is not null)
            return;
        var (code, args) = KeyOf(failure.Error);
        failure.Code = code ?? CodeForStatus(failure.StatusCode);
        failure.Args ??= args;
    }

    private static object NumberOf(string text) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var whole)
            ? whole
            : double.Parse(text, CultureInfo.InvariantCulture);
}
