using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Library;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LibraryController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? classId, CancellationToken ct)
        => Ok(await mediator.Send(new GetLibraryItemsQuery(classId), ct));

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> UploadMetadata([FromBody] UploadLibraryRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return Ok(await mediator.Send(new UploadLibraryItemCommand(
            request.Title, request.Description, request.MediaType, request.FilePath, request.MimeType, userId.Value), ct));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => Ok(await mediator.Send(new DeleteLibraryItemCommand(id, User.GetUserId()), ct));
}

public record UploadLibraryRequest(
    string Title,
    string? Description,
    MediaType MediaType,
    string FilePath,
    string MimeType);
