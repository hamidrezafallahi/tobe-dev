using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Api.Hubs;

/// <summary>
/// One-way channel for an open panel: the server tells a user's pages that a notification arrived. Addressed by
/// user id, so it needs no methods. Closed to guest accounts by the guest fence.
/// </summary>
[Authorize]
public class NotificationsHub : Hub;
