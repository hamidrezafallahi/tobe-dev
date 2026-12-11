using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/Users/lifecycle")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserLifecycleController(IUserLifecycleService lifecycle) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct,[FromQuery] string state="all",[FromQuery] int page=1,[FromQuery] int take=50)
        => (await lifecycle.ListAsync(User.GetUserId(),state,page,take,ct)).ToActionResult();

    [HttpPost("{id:int}/activate")]
    public async Task<IActionResult> Activate(int id,CancellationToken ct)
        => (await lifecycle.SetActiveAsync(User.GetUserId(),id,true,ct)).ToActionResult();

    [HttpPost("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id,CancellationToken ct)
        => (await lifecycle.SetActiveAsync(User.GetUserId(),id,false,ct)).ToActionResult();

    [HttpPost("{id:int}/restore")]
    public async Task<IActionResult> Restore(int id,CancellationToken ct)
        => (await lifecycle.RestoreAsync(User.GetUserId(),id,ct)).ToActionResult();

    [HttpPost("{id:int}/hard-delete")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> HardDelete(int id,[FromBody] PermanentDeleteRequest request,CancellationToken ct)
        => (await lifecycle.HardDeleteAsync(User.GetUserId(),id,request.Confirmed,request.CurrentPassword,ct)).ToActionResult();
}
public sealed class PermanentDeleteRequest
{
    public bool Confirmed {get;init;}
    public string CurrentPassword {get;init;}="";
}
