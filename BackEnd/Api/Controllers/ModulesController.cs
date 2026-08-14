using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Modules;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ModulesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int classId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetClassModulesQuery(classId, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("learning-path")]
    public async Task<IActionResult> LearningPath([FromQuery] int classId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetClassLearningPathQuery(classId, userId.Value), ct)).ToActionResult();
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Create([FromBody] CreateModuleRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreateClassModuleCommand(
            request.ClassId, request.Title ?? "", userId.Value), ct)).ToActionResult();
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateModuleRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdateClassModuleCommand(
            id, request.Title ?? "", request.IsPublished, userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteClassModuleCommand(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPut("reorder")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Reorder([FromBody] ReorderModulesRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new ReorderClassModulesCommand(
            request.ClassId, request.ModuleIds ?? [], userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{moduleId:int}/items/library")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> LinkLibrary(int moduleId, [FromBody] LinkLibraryItemRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new LinkLibraryToModuleCommand(
            moduleId, request.LibraryItemId, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{moduleId:int}/items/grammar")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> LinkGrammar(int moduleId, [FromBody] LinkGrammarItemRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new LinkGrammarToModuleCommand(
            moduleId, request.GrammarLessonId, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{moduleId:int}/items/external")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> AddExternalLink(int moduleId, [FromBody] AddExternalLinkRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new AddExternalLinkToModuleCommand(
            moduleId, request.Title ?? "", request.Url ?? "", userId.Value), ct)).ToActionResult();
    }

    [HttpPut("{moduleId:int}/items/reorder")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> ReorderItems(int moduleId, [FromBody] ReorderModuleItemsRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new ReorderModuleItemsCommand(
            moduleId, request.ItemIds ?? [], userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("items/{itemId:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> DeleteItem(int itemId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteModuleItemCommand(itemId, userId.Value), ct)).ToActionResult();
    }
}

public record CreateModuleRequest(int ClassId, string? Title);
public record UpdateModuleRequest(string? Title, bool? IsPublished);
public record ReorderModulesRequest(int ClassId, int[]? ModuleIds);
public record LinkLibraryItemRequest(int LibraryItemId);
public record LinkGrammarItemRequest(int GrammarLessonId);
public record AddExternalLinkRequest(string? Title, string? Url);
public record ReorderModuleItemsRequest(int[]? ItemIds);
