using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Quizzes;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class QuizzesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int classId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetClassQuizzesQuery(classId, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetClassQuizQuery(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Create([FromBody] CreateClassQuizRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var questions = (request.Questions ?? []).Select(q => new CreateQuizQuestionInput(
            q.Prompt ?? "",
            q.Type,
            q.SortOrder,
            (q.Choices ?? []).Select(c => new CreateQuizChoiceInput(c.Text ?? "", c.IsCorrect, c.SortOrder)).ToList()
        )).ToList();

        return (await mediator.Send(new CreateClassQuizCommand(
            request.ClassId,
            request.Title ?? "",
            request.MaxScore,
            request.IsPublished,
            questions,
            userId.Value,
            request.BankItemIds), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/questions/from-bank")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> AttachFromBank(
        int id,
        [FromBody] AttachBankQuestionsRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new AttachBankQuestionsCommand(
            id,
            request.BankItemIds ?? [],
            userId.Value), ct)).ToActionResult();
    }

    [HttpPut("{id:int}/publish")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Publish(int id, [FromBody] SetQuizPublishedRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SetQuizPublishedCommand(id, request.IsPublished, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/questions")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> AddQuestion(int id, [FromBody] CreateQuizQuestionRequest q, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var input = new CreateQuizQuestionInput(
            q.Prompt ?? "",
            q.Type,
            q.SortOrder,
            (q.Choices ?? []).Select(c => new CreateQuizChoiceInput(c.Text ?? "", c.IsCorrect, c.SortOrder)).ToList());
        return (await mediator.Send(new AddQuizQuestionCommand(id, input, userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}/questions/{questionId:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> RemoveQuestion(int id, int questionId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new RemoveQuizQuestionCommand(id, questionId, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("{id:int}/results")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Results(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetQuizResultsQuery(id, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("{id:int}/attempts/mine")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Mine(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyQuizAttemptQuery(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/attempts")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Submit(int id, [FromBody] SubmitQuizAttemptRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SubmitQuizAttemptCommand(
            id,
            userId.Value,
            request.Answers ?? []), ct)).ToActionResult();
    }
}

public record CreateQuizChoiceRequest(string? Text, bool IsCorrect, int SortOrder);

public record CreateQuizQuestionRequest(
    string? Prompt,
    QuizQuestionType Type,
    int SortOrder,
    List<CreateQuizChoiceRequest>? Choices);

public record CreateClassQuizRequest(
    int ClassId,
    string? Title,
    int MaxScore,
    bool? IsPublished,
    List<CreateQuizQuestionRequest>? Questions,
    List<int>? BankItemIds);

public record AttachBankQuestionsRequest(List<int>? BankItemIds);

public record SubmitQuizAttemptRequest(List<SubmitQuizAnswerDto>? Answers);

public record SetQuizPublishedRequest(bool IsPublished);
