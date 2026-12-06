using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Audit;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Developer}")]
public class AuditLogsController(IMediator mediator) : ControllerBase
{
    /// <summary>P085 — Director search across enroll/pay/role/grade/kick audit rows.</summary>
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? action,
        [FromQuery] string? entityType,
        [FromQuery] int? entityId,
        [FromQuery] int? actorUserId,
        [FromQuery] string? q,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int take = 100,
        CancellationToken ct = default,
        [FromQuery] int? page = null)
        => (await mediator.Send(new SearchAuditLogsQuery(
            action, entityType, entityId, actorUserId, q, fromUtc, toUtc, take, page), ct)).ToActionResult();
}
