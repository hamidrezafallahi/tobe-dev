using System.Security.Claims;
using Microsoft.AspNetCore.Diagnostics;

namespace Api;

/// <summary>The last stop for every exception a request throws: log it with its trace id, answer in the envelope.</summary>
internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var failure = ExceptionMapper.Map(exception);
        var traceId = ApiErrors.TraceIdOf(context);
        var method = context.Request.Method;
        var path = context.Request.Path.Value;
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");

        if (ExceptionMapper.IsUnexpected(failure))
            logger.LogError(exception, "Request failed TraceId={TraceId} {Method} {Path} UserId={UserId} Status={Status}",
                traceId, method, path, userId, failure.StatusCode);
        else
            logger.LogWarning("Request refused TraceId={TraceId} {Method} {Path} UserId={UserId} Status={Status} Reason={Reason}",
                traceId, method, path, userId, failure.StatusCode, exception.GetBaseException().Message);

        await ApiErrors.WriteAsync(context, failure, cancellationToken);
        return true;
    }
}
