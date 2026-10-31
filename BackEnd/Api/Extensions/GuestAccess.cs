using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace Api;

/// <summary>
/// Marks an endpoint a guest account (public class link, no password) may call. Everything else that
/// needs a signed-in user is closed to guests, so a new [Authorize] endpoint never opens to them by accident.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class GuestAccessAttribute : Attribute;

public static class GuestAccessFence
{
    /// <summary>Run after authentication: turns a guest away from any signed-in endpoint not marked [GuestAccess].</summary>
    public static IApplicationBuilder UseGuestAccessFence(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var endpoint = context.GetEndpoint();
        if (endpoint is not null
            && RoleNames.IsGuest(context.User.GetRole())
            && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null
            && endpoint.Metadata.GetMetadata<GuestAccessAttribute>() is null)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                isSuccess = false,
                error = "Guest accounts can only use the live class they joined.",
                statusCode = StatusCodes.Status403Forbidden
            });
            return;
        }

        await next();
    });
}
