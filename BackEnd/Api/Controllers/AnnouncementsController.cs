using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Announcements;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AnnouncementsController(IMediator mediator) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.GetUserId();
        
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyAnnouncementsQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Create([FromBody] CreateAnnouncementRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreateClassAnnouncementCommand(
            request.ClassId,
            request.Body ?? "",
            userId.Value,
            request.Title), ct)).ToActionResult();
    }
}

public record CreateAnnouncementRequest(int ClassId, string? Body, string? Title = null);
