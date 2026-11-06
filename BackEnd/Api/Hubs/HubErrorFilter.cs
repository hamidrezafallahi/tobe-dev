using Common;
using Microsoft.AspNetCore.SignalR;

namespace Api.Hubs;

/// <summary>
/// Hub calls fail the way HTTP requests do: a HubException carrying the envelope as JSON, with the same keys. Any
/// other exception is mapped and logged here, so a client never receives SignalR's bare "unexpected error" text.
/// </summary>
internal sealed class HubErrorFilter(ILogger<HubErrorFilter> logger) : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        try
        {
            return await next(invocationContext);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var failure = ex is HubException ? ServiceResponse.Failed(ex.Message) : ExceptionMapper.Map(ex);
            var traceId = ApiErrors.NewTraceId();
            ApiErrors.Stamp(failure, traceId);

            var method = invocationContext.HubMethodName;
            var userId = invocationContext.Context.UserIdentifier;
            if (ExceptionMapper.IsUnexpected(failure))
                logger.LogError(ex, "Hub call failed TraceId={TraceId} {Method} UserId={UserId}", traceId, method, userId);
            else
                logger.LogInformation("Hub call refused TraceId={TraceId} {Method} UserId={UserId} Reason={Reason}", traceId, method, userId, ex.GetBaseException().Message);

            throw new HubException(ApiErrors.ToHubMessage(failure), ex);
        }
    }
}
