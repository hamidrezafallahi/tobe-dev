using Api;
using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

[ApiController]
[Authorize]
[Route("api/Identity/changes")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public sealed class IdentityChangesController(IIdentityChangeService changes) : ControllerBase
{
    [HttpPost("users/{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Start(int id,[FromBody] StartIdentityChangeRequest request,CancellationToken ct)
        => (await changes.StartAsync(User.GetUserId(),id,request.Kind,request.Value,request.CurrentPassword,ct)).ToActionResult();

    [HttpGet("pending")]
    public async Task<IActionResult> Pending(CancellationToken ct)
        => (await changes.PendingAsync(User.GetUserId(),ct)).ToActionResult();

    [HttpPost("{id:guid}/confirm")]
    public async Task<IActionResult> Confirm(Guid id,[FromBody] ConfirmIdentityChangeRequest request,CancellationToken ct)
        => (await changes.ConfirmAsync(User.GetUserId(),id,request.CurrentPassword,request.OldCode,request.NewCode,ct)).ToActionResult();
}

// Classes rather than records to avoid generated secret-bearing ToString.
public sealed class StartIdentityChangeRequest
{
    public string Kind { get; init; }="";
    public string Value { get; init; }="";
    public string CurrentPassword { get; init; }="";
}
public sealed class ConfirmIdentityChangeRequest
{
    public string CurrentPassword { get; init; }="";
    public string OldCode { get; init; }="";
    public string NewCode { get; init; }="";
}
