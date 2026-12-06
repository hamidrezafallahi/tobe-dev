using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.PublicSite;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

internal static class PublicSiteRoles
{
    public const string Staff = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}";
}

/// <summary>Public course catalogue (marketing pages) + Staff editing of the public info.</summary>
[ApiController]
[Route("api/[controller]")]
public class PublicCoursesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List([FromQuery] string? language, [FromQuery] string? level, CancellationToken ct)
        => (await mediator.Send(new GetPublicCoursesQuery(language, level), ct)).ToActionResult();

    [HttpGet("{courseId:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(int courseId, CancellationToken ct)
        => (await mediator.Send(new GetPublicCourseQuery(courseId), ct)).ToActionResult();

    [HttpGet("admin")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> Admin(CancellationToken ct)
        => (await mediator.Send(new GetCoursePublicProfilesAdminQuery(), ct)).ToActionResult();

    [HttpPut("{courseId:int}/profile")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> Upsert(int courseId, [FromBody] UpsertCoursePublicProfileRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpsertCoursePublicProfileCommand(
            courseId,
            request.Language,
            request.ShortDescription,
            request.Description,
            request.Highlights,
            request.Audience,
            request.ImageUrl,
            request.TeachingModes,
            request.IsPublished,
            request.SortOrder,
            userId.Value), ct)).ToActionResult();
    }
}

/// <summary>Public teacher directory + Staff editing of teacher profiles.</summary>
[ApiController]
[Route("api/[controller]")]
public class TeachersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List([FromQuery] string? language, CancellationToken ct)
        => (await mediator.Send(new GetPublicTeachersQuery(language), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => (await mediator.Send(new GetPublicTeacherQuery(id), ct)).ToActionResult();

    [HttpGet("admin")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> Admin(CancellationToken ct)
        => (await mediator.Send(new GetTeacherProfilesAdminQuery(), ct)).ToActionResult();

    [HttpPut("admin/{teacherUserId:int}")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> Upsert(int teacherUserId, [FromBody] UpsertTeacherProfileRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpsertTeacherProfileCommand(
            teacherUserId,
            request.Headline,
            request.Bio,
            request.TeachingStyle,
            request.PhotoUrl,
            request.YearsOfExperience,
            request.TeachingModes,
            request.Languages?.Select(l => new TeacherLanguageInput(l.Language, l.Levels)).ToList(),
            request.IsPublished,
            request.SortOrder,
            userId.Value,
            request.IntroVideoUrl), ct)).ToActionResult();
    }
}

/// <summary>Learner reviews of the institute and of teachers. Shown publicly only after Staff approval.</summary>
[ApiController]
[Route("api/[controller]")]
public class ReviewsController(IMediator mediator) : ControllerBase
{
    [HttpGet("institute")]
    [AllowAnonymous]
    public async Task<IActionResult> Institute([FromQuery] int take = 20, CancellationToken ct = default)
        => (await mediator.Send(new GetInstituteReviewsQuery(take), ct)).ToActionResult();

    [HttpGet("eligibility")]
    [Authorize]
    public async Task<IActionResult> Eligibility([FromQuery] int? teacherProfileId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetReviewEligibilityQuery(teacherProfileId, userId.Value), ct)).ToActionResult();
    }

    [HttpPost]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    public async Task<IActionResult> Submit([FromBody] SubmitReviewRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SubmitReviewCommand(
            request.TeacherProfileId, request.Rating, request.Comment ?? string.Empty, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("admin")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> Admin([FromQuery] string? status, [FromQuery] int take = 100, CancellationToken ct = default)
        => (await mediator.Send(new GetReviewsAdminQuery(status, take), ct)).ToActionResult();

    [HttpGet("admin/page")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> AdminPage(
        [FromQuery] string? status,
        [FromQuery] string? target,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
        => (await mediator.Send(new GetReviewsAdminPageQuery(status, target, q, page, pageSize), ct)).ToActionResult();

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public Task<IActionResult> Approve(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ModerateReviewRequest? request, CancellationToken ct)
        => Moderate(id, true, request?.Note, ct);

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public Task<IActionResult> Reject(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ModerateReviewRequest? request, CancellationToken ct)
        => Moderate(id, false, request?.Note, ct);

    private async Task<IActionResult> Moderate(int id, bool approve, string? note, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new ModerateReviewCommand(id, approve, note, userId.Value), ct)).ToActionResult();
    }
}

/// <summary>Public level-assessment requests (تعیین سطح). Anonymous create; Staff list and follow up.</summary>
[ApiController]
[Route("api/[controller]")]
public class PlacementRequestsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    public async Task<IActionResult> Create([FromBody] CreatePlacementRequestRequest request, CancellationToken ct)
        => (await mediator.Send(new CreatePlacementRequestCommand(
            request.FirstName ?? string.Empty,
            request.LastName ?? string.Empty,
            request.Phone ?? string.Empty,
            request.Age,
            request.Language ?? string.Empty,
            request.CurrentLevel,
            request.PreferredMode,
            request.PreferredTime,
            request.Notes,
            request.Email,
            request.RequestedClassId), ct)).ToActionResult();

    [HttpGet]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int take = 50,
        CancellationToken ct = default,
        [FromQuery] int? page = null,
        [FromQuery] int? id = null)
        => (await mediator.Send(new GetPlacementRequestsQuery(status, search, take, page, id), ct)).ToActionResult();

    [HttpPut("{id:int}/status")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdatePlacementRequestStatusRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdatePlacementRequestStatusCommand(
            id, request.Status ?? string.Empty, request.StaffNote, userId.Value), ct)).ToActionResult();
    }
}

public record UpsertCoursePublicProfileRequest(
    string Language,
    string? ShortDescription,
    string? Description,
    string? Highlights,
    string? Audience,
    string? ImageUrl,
    List<string>? TeachingModes,
    bool IsPublished,
    int SortOrder = 0);

public record TeacherLanguageRequest(string Language, List<string>? Levels);

public record UpsertTeacherProfileRequest(
    string? Headline,
    string? Bio,
    string? TeachingStyle,
    string? PhotoUrl,
    int? YearsOfExperience,
    List<string>? TeachingModes,
    List<TeacherLanguageRequest>? Languages,
    bool IsPublished,
    int SortOrder = 0,
    string? IntroVideoUrl = null);

public record SubmitReviewRequest(int? TeacherProfileId, int Rating, string? Comment);

public record ModerateReviewRequest(string? Note);

public record CreatePlacementRequestRequest(
    string? FirstName,
    string? LastName,
    string? Phone,
    int Age,
    string? Language,
    string? CurrentLevel,
    string? PreferredMode,
    string? PreferredTime,
    string? Notes,
    string? Email,
    int? RequestedClassId = null);

public record UpdatePlacementRequestStatusRequest(string? Status, string? StaffNote);
