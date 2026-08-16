using Api;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Assignments;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AssignmentsController(IMediator mediator, ISubmissionFileStore files) : ControllerBase
{
    [HttpGet("inbox")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Inbox(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetHomeworkInboxQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int classId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetClassAssignmentsQuery(classId, userId.Value), ct)).ToActionResult();
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Create([FromBody] CreateAssignmentRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreateClassAssignmentCommand(
            request.ClassId,
            request.Title ?? "",
            request.Instructions,
            request.DueAtUtc,
            request.MaxScore,
            request.SubmissionType,
            request.AllowLate,
            request.ModuleId,
            userId.Value), ct)).ToActionResult();
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateAssignmentRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdateClassAssignmentCommand(
            id,
            request.Title ?? "",
            request.Instructions,
            request.DueAtUtc,
            request.MaxScore,
            request.SubmissionType,
            request.AllowLate,
            request.ModuleId,
            userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteClassAssignmentCommand(id, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("{id:int}/submission")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> GetMine(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyAssignmentSubmissionQuery(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPut("{id:int}/submission")]
    [Authorize(Roles = RoleNames.Student)]
    [EnableRateLimiting(RateLimitPolicies.Upload)]
    public async Task<IActionResult> SaveDraft(int id, CancellationToken ct)
        => await UpsertAsync(id, submit: false, ct);

    [HttpPost("{id:int}/submission/submit")]
    [Authorize(Roles = RoleNames.Student)]
    [EnableRateLimiting(RateLimitPolicies.Upload)]
    public async Task<IActionResult> Submit(int id, CancellationToken ct)
        => await UpsertAsync(id, submit: true, ct);

    [HttpGet("{id:int}/submissions")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Queue(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetAssignmentSubmissionsQuery(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/submissions/{submissionId:int}/grade")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Grade(int id, int submissionId, [FromBody] GradeSubmissionRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GradeAssignmentSubmissionCommand(
            id,
            submissionId,
            request.Score,
            request.Feedback,
            request.RubricContent,
            request.RubricOrganization,
            request.RubricLanguage,
            userId.Value), ct)).ToActionResult();
    }

    private async Task<IActionResult> UpsertAsync(int assignmentId, bool submit, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var (bodyText, linkUrl, file) = await ReadSubmissionInputAsync(ct);
        string? filePath = null;
        string? originalName = null;
        if (file is { Length: > 0 })
        {
            var fileError = SubmissionFileRules.Validate(file.FileName, file.ContentType, file.Length);
            if (fileError is not null)
                return ServiceResult<AssignmentSubmissionDto>.Failed(fileError).ToActionResult();

            await using var stream = file.OpenReadStream();
            filePath = await files.SaveAsync(
                assignmentId, userId.Value, file.FileName, stream, ct);
            originalName = Path.GetFileName(file.FileName);
        }

        return (await mediator.Send(new UpsertAssignmentSubmissionCommand(
            assignmentId,
            userId.Value,
            bodyText,
            linkUrl,
            filePath,
            originalName,
            submit), ct)).ToActionResult();
    }

    private async Task<(string? BodyText, string? LinkUrl, IFormFile? File)> ReadSubmissionInputAsync(
        CancellationToken ct)
    {
        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(ct);
            string? bodyText = form.ContainsKey("bodyText") ? form["bodyText"].ToString() : null;
            string? linkUrl = form.ContainsKey("linkUrl") ? form["linkUrl"].ToString() : null;
            return (bodyText, linkUrl, form.Files.GetFile("file"));
        }

        if (Request.ContentLength is > 0)
        {
            var json = await Request.ReadFromJsonAsync<UpsertSubmissionRequest>(ct);
            return (json?.BodyText, json?.LinkUrl, null);
        }

        return (null, null, null);
    }
}

public record CreateAssignmentRequest(
    int ClassId,
    string? Title,
    string? Instructions,
    DateTime DueAtUtc,
    int MaxScore,
    SubmissionType SubmissionType,
    bool AllowLate,
    int? ModuleId);

public record UpdateAssignmentRequest(
    string? Title,
    string? Instructions,
    DateTime DueAtUtc,
    int MaxScore,
    SubmissionType SubmissionType,
    bool AllowLate,
    int? ModuleId);

public record UpsertSubmissionRequest(string? BodyText, string? LinkUrl);

public record GradeSubmissionRequest(
    int Score,
    string? Feedback,
    int? RubricContent,
    int? RubricOrganization,
    int? RubricLanguage);
