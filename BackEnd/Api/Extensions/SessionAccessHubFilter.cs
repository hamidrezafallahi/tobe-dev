using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;

namespace Api;

// Invocation checks plus a connection-lifetime monitor for passive subscribers.
// Each poll uses a fresh scope; no scoped DbContext is shared with hub methods.
public sealed class SessionAccessHubFilter(IServiceScopeFactory scopes) : IHubFilter
{
    public async Task OnConnectedAsync(HubLifetimeContext context,Func<HubLifetimeContext,Task> next)
    {
        var caller=context.Context;
        await using(var scope=scopes.CreateAsyncScope())
        {
            if(!await SessionAccess.IsCurrentAsync(caller.User,scope.ServiceProvider.GetRequiredService<AppDbContext>(),caller.ConnectionAborted))
            { caller.Abort(); return; }
        }
        await next(context);
        _=MonitorAsync(caller);
    }

    private async Task MonitorAsync(HubCallerContext caller)
    {
        try
        {
            using var timer=new PeriodicTimer(TimeSpan.FromSeconds(5));
            while(await timer.WaitForNextTickAsync(caller.ConnectionAborted))
            {
                await using var scope=scopes.CreateAsyncScope();
                if(!await SessionAccess.IsCurrentAsync(caller.User,scope.ServiceProvider.GetRequiredService<AppDbContext>(),caller.ConnectionAborted))
                { caller.Abort(); return; }
            }
        }
        catch(OperationCanceledException) when(caller.ConnectionAborted.IsCancellationRequested) { }
        catch(Exception) { caller.Abort(); }
    }

    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        // Independent context prevents tracked stale entities from influencing the security decision.
        await using var scope=scopes.CreateAsyncScope();
        if(!await SessionAccess.IsCurrentAsync(invocationContext.Context.User,
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),invocationContext.Context.ConnectionAborted))
        {
            invocationContext.Context.Abort();
            throw new HubException("Session is no longer valid.");
        }
        return await next(invocationContext);
    }
}
