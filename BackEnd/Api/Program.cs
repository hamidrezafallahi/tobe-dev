using Microsoft.AspNetCore.HttpOverrides;
using System.Net;
using System.Text;
using Api.Hubs;
using Api.AgentInterface;
using LanguageInstitute.Application;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Infrastructure;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Services.LiveKit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

// Redeploy trigger 2026-10-24: comment only, no behaviour change.
namespace Api;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        if (!builder.Environment.IsEnvironment("Testing"))
            builder.WebHost.UseUrls("http://0.0.0.0:8080");

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var network in Api.Security.InternalNetworks.All)
                options.KnownIPNetworks.Add(network);
            foreach (var address in builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [])
                options.KnownProxies.Add(IPAddress.Parse(address));
        });
        builder.Services.AddRateLimiter(options => {
            options.AddPolicy("public-analytics", http => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions {
                    PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
        });
        builder.Services.AddControllers();
        builder.Services.AddApiErrorResponses();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo { Title = "کالج زبان tobe API", Version = "1.0.0" });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "Bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter JWT as: Bearer {token}"
            });
            c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
            });
        });

        builder.Services.AddApplication();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddLiveKitMedia(builder.Configuration);
        if (RateLimitingSetup.IsEnabled(builder.Configuration, builder.Environment))
            builder.Services.AddInstituteRateLimiting(builder.Configuration);
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<LanguageInstitute.Infrastructure.Services.InvoiceOverdueHostedService>();
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<LanguageInstitute.Infrastructure.Services.AutoBackupHostedService>();
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<LiveSessionAutoCloseHostedService>();
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<LibraryPlaybackHostedService>();
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<NotificationDeliveryHostedService>();
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<SessionStartReminderHostedService>();
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<NotificationSweepHostedService>();
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<LanguageInstitute.Infrastructure.Services.IndexNowDispatchHostedService>();
        builder.Services.AddSingleton<SessionAccessHubFilter>();
        builder.Services.AddSignalR(options => { options.AddFilter<HubErrorFilter>(); options.AddFilter<SessionAccessHubFilter>(); });
        builder.Services.AddHealthChecks();

        var jwtKey = builder.Configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
            throw new InvalidOperationException("Jwt:Key must be set and at least 32 characters.");

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.Zero,
                    ValidIssuer = builder.Configuration["Jwt:Issuer"],
                    ValidAudience = builder.Configuration["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                    RoleClaimType = System.Security.Claims.ClaimTypes.Role,
                    NameClaimType = System.Security.Claims.ClaimTypes.Name
                };

                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                        if (!await SessionAccess.IsCurrentAsync(context.Principal, db, context.HttpContext.RequestAborted))
                            context.Fail("Session is no longer valid.");
                    },
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                            context.Token = accessToken;
                        return Task.CompletedTask;
                    }
                };
            });

        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(RoleNames.Developer, p => p.RequireRole(RoleNames.Developer));
            options.AddPolicy(RoleNames.Director, p => p.RequireRole(RoleNames.Director));
            options.AddPolicy(RoleNames.Staff, p => p.RequireRole(RoleNames.Staff));
            options.AddPolicy(RoleNames.Teacher, p => p.RequireRole(RoleNames.Teacher));
            options.AddPolicy(RoleNames.Student, p => p.RequireRole(RoleNames.Student));
            options.AddPolicy("AdminRoles", p => p.RequireRole(RoleNames.AdminRoles));
        });

        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?.Where(o => !string.IsNullOrWhiteSpace(o))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("AllowFrontend", policy =>
            {
                if (allowedOrigins.Length > 0)
                {
                    policy.WithOrigins(allowedOrigins)
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials();
                }
                else
                {
                    policy.AllowAnyHeader().AllowAnyMethod().SetIsOriginAllowed(_ => true).AllowCredentials();
                }
            });
        });

        var workloadMcpEnabled = McpOAuthHosting.AddWorkload(builder.Services, builder.Configuration, builder.Environment);
        var delegatedMcpEnabled = workloadMcpEnabled && DelegatedOAuth.Enabled(builder.Configuration);
        var mcpTransportEnabled = AgentInterfaceHosting.AddPublic(builder.Services, builder.Configuration, builder.Environment, workloadMcpEnabled, delegatedMcpEnabled);
        var app = builder.Build();
        app.UseForwardedHeaders();
        if (await DelegatedOAuth.TryRunOperatorAsync(app)) return;
        if (await WorkloadClients.TryRunOperatorAsync(app, workloadMcpEnabled)) return;
        if (workloadMcpEnabled)
        {
            await McpOAuthHosting.RequireMigratedAsync(app);
            McpOAuthHosting.UseIssuerGuard(app);
        }
        if (mcpTransportEnabled) AgentInterfaceHosting.UseTransportGuard(app, workloadMcpEnabled, delegatedMcpEnabled);

        app.UseExceptionHandler();
        app.UseEnvelopeForEmptyErrors();

        if (app.Environment.IsDevelopment() || builder.Configuration.GetValue("Swagger:Enabled", false))
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseCors("AllowFrontend");
        app.UseStaticFiles();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseGuestAccessFence();
        if (RateLimitingSetup.IsEnabled(app.Configuration, app.Environment))
            app.UseRateLimiter();
        else
            app.UseWhen(http => http.Request.Path.StartsWithSegments("/api/PublicAnalytics") ||
                mcpTransportEnabled && http.Request.Path.StartsWithSegments("/mcp"), branch => branch.UseRateLimiter());

        app.MapControllers();
        if (mcpTransportEnabled && app.Configuration.GetValue<bool>("AgentInterface:Enabled"))
            AgentInterfaceHosting.MapPublic(app);
        if (workloadMcpEnabled)
        {
            McpOAuthHosting.MapEndpoints(app);
            AgentInterfaceHosting.MapWorkload(app);
            if (delegatedMcpEnabled) AgentInterfaceHosting.MapDelegated(app);
        }
        app.MapHub<ClassroomHub>("/hubs/classroom").WithMetadata(new GuestAccessAttribute());
        app.MapHub<NotificationsHub>("/hubs/notifications");
        app.MapHealthChecks("/health");

        await DatabaseInitializer.InitializeAsync(app.Services);
        LibraryFileStore.CheckWritable(app.Environment, app.Logger);

        await app.RunAsync();
    }
}
