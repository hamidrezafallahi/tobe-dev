using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Api;

public static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string Upload = "upload";
}

internal static class RateLimitingSetup
{
    public static bool IsEnabled(IConfiguration config, IHostEnvironment env)
    {
        if (env.IsEnvironment("Testing"))
            return config.GetValue("RateLimiting:ForceInTests", false);
        return config.GetValue("RateLimiting:Enabled", true);
    }

    public static IServiceCollection AddInstituteRateLimiting(
        this IServiceCollection services,
        IConfiguration config)
    {
        var authLimit = Math.Max(1, config.GetValue("RateLimiting:AuthPermitLimit", 10));
        var authWindow = Math.Max(1, config.GetValue("RateLimiting:AuthWindowSeconds", 60));
        var uploadLimit = Math.Max(1, config.GetValue("RateLimiting:UploadPermitLimit", 20));
        var uploadWindow = Math.Max(1, config.GetValue("RateLimiting:UploadWindowSeconds", 60));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (ctx, token) =>
            {
                ctx.HttpContext.Response.Headers.RetryAfter =
                    Math.Max(authWindow, uploadWindow).ToString();
                await ctx.HttpContext.Response.WriteAsJsonAsync(new
                {
                    isSuccess = false,
                    error = "Too many requests. Slow down.",
                    statusCode = 429
                }, token);
            };

            options.AddPolicy(RateLimitPolicies.Auth, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: ClientIp.PartitionKey(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = authLimit,
                        QueueLimit = 0,
                        Window = TimeSpan.FromSeconds(authWindow)
                    }));

            options.AddPolicy(RateLimitPolicies.Upload, httpContext =>
            {
                var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? httpContext.User.FindFirstValue("sub");
                var key = string.IsNullOrWhiteSpace(userId)
                    ? "ip:" + ClientIp.PartitionKey(httpContext)
                    : "u:" + userId;
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: key,
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = uploadLimit,
                        QueueLimit = 0,
                        Window = TimeSpan.FromSeconds(uploadWindow)
                    });
            });
        });

        return services;
    }
}
