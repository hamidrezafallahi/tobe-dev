using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Surveys;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/MidcourseSurveys")]
[Authorize]
public sealed class MidcourseSurveysController(IMediator mediator) : ControllerBase
{
    private const string Staff = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}";

    [HttpGet("questions")]
    [Authorize(Roles = Staff)]
    public async Task<IActionResult> Questions(CancellationToken ct, int page = 1, int pageSize = 20)
        => (await mediator.Send(new ListSurveyQuestions(page, pageSize), ct)).ToActionResult();

    [HttpPost("questions")]
    [Authorize(Roles = Staff)]
    public async Task<IActionResult> AddQuestion(QuestionRequest request, CancellationToken ct)
        => User.GetUserId() is int userId
            ? (await mediator.Send(new AddSurveyQuestion(request.Prompt, request.Kind, request.Options, userId), ct)).ToActionResult()
            : Unauthorized();

    [HttpGet("{classId:int}/configuration")]
    [Authorize(Roles = Staff)]
    public async Task<IActionResult> Configuration(int classId, CancellationToken ct)
        => User.GetUserId() is int userId
            ? (await mediator.Send(new GetMidcourseSurvey(classId, userId, true), ct)).ToActionResult() : Unauthorized();

    [HttpPut("{classId:int}/configuration")]
    [Authorize(Roles = Staff)]
    public async Task<IActionResult> Configure(int classId, ConfigurationRequest request, CancellationToken ct)
        => User.GetUserId() is int userId
            ? (await mediator.Send(new ConfigureMidcourseSurvey(classId, request.QuestionIds, request.SelectAll, request.Required, userId), ct)).ToActionResult()
            : Unauthorized();

    [HttpGet("{classId:int}")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Form(int classId, CancellationToken ct)
        => User.GetUserId() is int userId
            ? (await mediator.Send(new GetMidcourseSurvey(classId, userId, false), ct)).ToActionResult() : Unauthorized();

    [HttpPost("{classId:int}")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Submit(int classId, SubmitRequest request, CancellationToken ct)
        => User.GetUserId() is int userId
            ? (await mediator.Send(new SubmitMidcourseSurvey(classId, userId, request.Answers), ct)).ToActionResult()
            : Unauthorized();

    [HttpGet("{classId:int}/results")]
    [Authorize(Roles = Staff + "," + RoleNames.Teacher)]
    public async Task<IActionResult> Results(int classId, CancellationToken ct, int page = 1, int pageSize = 20)
        => User.GetUserId() is int userId
            ? (await mediator.Send(new GetMidcourseResults(classId, userId, page, pageSize), ct)).ToActionResult()
            : Unauthorized();

    public sealed record QuestionRequest(string Prompt, string Kind, string[]? Options);
    public sealed record ConfigurationRequest(int[]? QuestionIds, bool SelectAll, bool Required);
    public sealed record SubmitRequest(SurveyAnswer[]? Answers);
}
