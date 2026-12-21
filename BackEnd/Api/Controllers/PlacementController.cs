using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Placement;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PlacementController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListPublished(CancellationToken ct)
        => (await mediator.Send(new GetPublishedPlacementTestsQuery(), ct)).ToActionResult();

    [HttpGet("suggestions")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Suggestions([FromQuery] int studentUserId, CancellationToken ct)
    {
        if (studentUserId <= 0)
            return ServiceResult<object>.Failed("studentUserId is required.").ToActionResult();
        return (await mediator.Send(new GetPlacementAdmissionQuery(studentUserId), ct)).ToActionResult();
    }

    [HttpGet("attempts/recent")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> RecentAttempts([FromQuery] int take = 10, CancellationToken ct = default)
        => (await mediator.Send(new GetRecentPlacementAttemptsQuery(take), ct)).ToActionResult();

    // ----- staff: manage tests and questions -----
    private const string Managers = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}";

    [HttpGet("admin")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminList(CancellationToken ct)
        => (await mediator.Send(new GetPlacementTestsForAdminQuery(), ct)).ToActionResult();

    [HttpGet("admin/{id:int}")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminGet(int id, CancellationToken ct)
        => (await mediator.Send(new GetPlacementTestForAdminQuery(id), ct)).ToActionResult();

    [HttpPost("admin")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminCreate([FromBody] PlacementTestForm form, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreatePlacementTestCommand(form.Title ?? string.Empty, userId.Value), ct)).ToActionResult();
    }

    [HttpPut("admin/{id:int}")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminUpdate(int id, [FromBody] PlacementTestForm form, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdatePlacementTestCommand(id, form.Title ?? string.Empty, form.IsPublished, userId.Value), ct))
            .ToActionResult();
    }

    [HttpDelete("admin/{id:int}")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminDelete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeletePlacementTestCommand(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("admin/{id:int}/questions")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminAddQuestion(int id, [FromBody] PlacementQuestionInput input, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new AddPlacementQuestionCommand(id, input, userId.Value), ct)).ToActionResult();
    }

    [HttpPut("admin/questions/{questionId:int}")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminUpdateQuestion(int questionId, [FromBody] PlacementQuestionInput input, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdatePlacementQuestionCommand(questionId, input, userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("admin/questions/{questionId:int}")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminDeleteQuestion(int questionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeletePlacementQuestionCommand(questionId, userId.Value), ct)).ToActionResult();
    }

    [HttpPut("admin/{id:int}/order")]
    [Authorize(Roles = Managers)]
    public async Task<IActionResult> AdminReorder(int id, [FromBody] PlacementOrderForm form, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new ReorderPlacementQuestionsCommand(id, form.QuestionIds ?? [], userId.Value), ct)).ToActionResult();
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => (await mediator.Send(new GetPlacementTestQuery(id), ct)).ToActionResult();

    [HttpGet("attempts/mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyPlacementAttemptsQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/attempts")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Submit(int id, [FromBody] SubmitPlacementAttemptRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SubmitPlacementAttemptCommand(
            id,
            userId.Value,
            request.Answers ?? []), ct)).ToActionResult();
    }
}

public record SubmitPlacementAttemptRequest(List<SubmitPlacementAnswerDto>? Answers);

public record PlacementTestForm(string? Title, bool IsPublished);

public record PlacementOrderForm(List<int>? QuestionIds);
