using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Notifications;

/// <summary>
/// The server sends requests to whatever endpoint a browser registers, so only the browsers' own push services are
/// accepted; otherwise a signed-in user could point the server at any address.
/// </summary>
public static class WebPushEndpoint
{
    private static readonly string[] ExactHosts = ["fcm.googleapis.com", "web.push.apple.com"];
    private static readonly string[] HostSuffixes = [".push.services.mozilla.com", ".push.apple.com", ".notify.windows.com"];

    public static bool IsAllowed(string? endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
            return false;
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo))
            return false;

        var host = uri.IdnHost.ToLowerInvariant();
        return ExactHosts.Contains(host) || HostSuffixes.Any(host.EndsWith);
    }
}

public class SavePushSubscriptionCommandHandler(IUnitOfWork db)
    : IRequestHandler<SavePushSubscriptionCommand, ServiceResult<PushSubscriptionStateDto>>
{
    /// <summary>Oldest devices beyond this stop receiving: nobody needs more, and it bounds one user's fan-out.</summary>
    public const int MaxDevicesPerUser = 10;

    public async Task<ServiceResult<PushSubscriptionStateDto>> Handle(SavePushSubscriptionCommand request, CancellationToken cancellationToken)
    {
        if (request.Endpoint.Length > WebPushSubscription.EndpointMaxLength || !WebPushEndpoint.IsAllowed(request.Endpoint))
            return ServiceResult<PushSubscriptionStateDto>.Failed("Unknown push service.");
        if (string.IsNullOrWhiteSpace(request.P256dh) || request.P256dh.Length > WebPushSubscription.KeyMaxLength
            || string.IsNullOrWhiteSpace(request.Auth) || request.Auth.Length > WebPushSubscription.KeyMaxLength)
            return ServiceResult<PushSubscriptionStateDto>.Failed("Invalid push keys.");

        var existing = await db.WebPushSubscriptions
            .FirstOrDefaultAsync(s => s.Endpoint == request.Endpoint, cancellationToken);
        if (existing is null)
            db.WebPushSubscriptions.Add(WebPushSubscription.Register(
                request.UserId, request.Endpoint, request.P256dh, request.Auth));
        else
            existing.Refresh(request.UserId, request.P256dh, request.Auth);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (existing is null)
        {
            // Two tabs registered the same browser at once; the other request saved it.
            return ServiceResult<PushSubscriptionStateDto>.Ok(new PushSubscriptionStateDto(true));
        }

        var surplus = await db.WebPushSubscriptions
            .Where(s => s.UserId == request.UserId)
            .OrderByDescending(s => s.LastSeenAt)
            .Skip(MaxDevicesPerUser)
            .ToListAsync(cancellationToken);
        if (surplus.Count > 0)
        {
            foreach (var old in surplus)
                db.WebPushSubscriptions.Remove(old);
            await db.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<PushSubscriptionStateDto>.Ok(new PushSubscriptionStateDto(true));
    }
}

public class RemovePushSubscriptionCommandHandler(IUnitOfWork db)
    : IRequestHandler<RemovePushSubscriptionCommand, ServiceResult<PushSubscriptionStateDto>>
{
    public async Task<ServiceResult<PushSubscriptionStateDto>> Handle(RemovePushSubscriptionCommand request, CancellationToken cancellationToken)
    {
        var subscription = await db.WebPushSubscriptions
            .FirstOrDefaultAsync(s => s.Endpoint == request.Endpoint && s.UserId == request.UserId, cancellationToken);
        if (subscription is not null)
        {
            db.WebPushSubscriptions.Remove(subscription);
            await db.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<PushSubscriptionStateDto>.Ok(new PushSubscriptionStateDto(false));
    }
}
