namespace Common;

public class ServiceResponse
{
    public bool IsSuccess { get; set; }
    public string? Error { get; set; }
    public int StatusCode { get; set; } = 200;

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
