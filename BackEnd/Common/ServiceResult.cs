namespace Common;

public class ServiceResponse
{
    public bool IsSuccess { get; set; }
    public string? Error { get; set; }

    public static ServiceResponse Ok() => new() { IsSuccess = true, Error = null };

    public static ServiceResponse Failed(string error) => new() { IsSuccess = false, Error = error };
}

public class ServiceResult<T> : ServiceResponse where T : class
{
    public T? Data { get; set; }

    public static ServiceResult<T> Ok(T data) => new()
    {
        IsSuccess = true,
        Data = data,
        Error = null
    };

    public static new ServiceResult<T> Failed(string error) => new()
    {
        IsSuccess = false,
        Error = error
    };
}
