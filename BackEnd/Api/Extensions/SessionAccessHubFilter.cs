using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;

namespace Api;

// Existing authenticated connections must recheck before every server invocation.
// Passive broadcast disconnect/connection tracking remains a rollout gate.
public sealed class SessionAccessHubFilter : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var db=invocationContext.ServiceProvider.GetRequiredService<AppDbContext>();
        if(!await SessionAccess.IsCurrentAsync(invocationContext.Context.User,db,invocationContext.Context.ConnectionAborted))
        {
            invocationContext.Context.Abort();
            throw new HubException("Session is no longer valid.");
        }
        return await next(invocationContext);
    }
}
