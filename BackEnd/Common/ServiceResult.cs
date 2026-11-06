using System.Text.Json.Serialization;

namespace Common;

/// <summary>
/// The envelope of every API answer. <see cref="Error"/> is English text for developers and logs; the frontend
/// shows the translation of <see cref="Code"/>, never that text. See docs/error-handling.md.
/// </summary>
public class ServiceResponse
{
    public bool IsSuccess { get; set; }
    public string? Error { get; set; }
    public int StatusCode { get; set; } = 200;

    /// <summary>Stable key of the failure in the frontend's error dictionary (see <see cref="ErrorCatalog"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Code { get; set; }

    /// <summary>Values for the placeholders of the translated message.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, object>? Args { get; set; }

    /// <summary>What was wrong with each field, when the request itself was invalid.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FieldError>? FieldErrors { get; set; }

    /// <summary>Finds this request in the server log; set where the answer leaves the API.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TraceId { get; set; }

    public static ServiceResponse Ok() => new() { IsSuccess = true, Error = null, StatusCode = 200 };

    public static ServiceResponse Failed(string error, int statusCode = 400) => new()
    {
        IsSuccess = false,
        Error = error,
        StatusCode = statusCode
    };
}

public class ServiceResult<T> : ServiceResponse where T : class
{
    public T? Data { get; set; }

    public static ServiceResult<T> Ok(T data) => new()
    {
        IsSuccess = true,
        Data = data,
        Error = null,
        StatusCode = 200
    };

    public static new ServiceResult<T> Failed(string error, int statusCode = 400) => new()
    {
        IsSuccess = false,
        Error = error,
        StatusCode = statusCode
    };

    public static ServiceResult<T> NotFound(string error) => Failed(error, 404);

    public static ServiceResult<T> Forbidden(string error) => Failed(error, 403);

    public static ServiceResult<T> Conflict(string error) => Failed(error, 409);
}

/// <summary>One invalid field: its camelCase name, the broken rule (<see cref="ErrorCodes.Rules"/>) and the rule's values.</summary>
public sealed record FieldError(
    string Field,
    string Rule,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, object>? Args = null);
