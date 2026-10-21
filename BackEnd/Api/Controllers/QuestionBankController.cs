using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.QuestionBank;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
public class QuestionBankController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? level, CancellationToken ct)
        => (await mediator.Send(new GetQuestionBankQuery(level), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateQuestionBankItemRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var choices = (request.Choices ?? [])
            .Select(c => new CreateQuestionBankChoiceInput(c.Text ?? "", c.IsCorrect, c.SortOrder))
            .ToList();

        return (await mediator.Send(new CreateQuestionBankItemCommand(
            request.Prompt ?? "",
            request.Type,
            request.LevelCode ?? "",
            choices,
            userId.Value), ct)).ToActionResult();
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] CreateQuestionBankItemRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var choices = (request.Choices ?? [])
            .Select(c => new CreateQuestionBankChoiceInput(c.Text ?? "", c.IsCorrect, c.SortOrder))
            .ToList();
        return (await mediator.Send(new UpdateQuestionBankItemCommand(
            id, request.Prompt ?? "", request.Type, request.LevelCode ?? "", choices, userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteQuestionBankItemCommand(id, userId.Value), ct)).ToActionResult();
    }
}

public record CreateQuestionBankChoiceRequest(string? Text, bool IsCorrect, int SortOrder);

public record CreateQuestionBankItemRequest(
    string? Prompt,
    QuizQuestionType Type,
    string? LevelCode,
    List<CreateQuestionBankChoiceRequest>? Choices);
