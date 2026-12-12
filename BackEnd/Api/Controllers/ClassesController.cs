using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Classes;
using LanguageInstitute.Application.Features.Waitlist;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ClassesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => (await mediator.Send(new GetClassesQuery(), ct)).ToActionResult();

    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyClassesQuery(userId.Value), ct)).ToActionResult();
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetClassByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Create([FromBody] CreateClassRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateClassCommand(
            request.Title, request.Level, request.TermId, request.TeacherUserId, request.Capacity, User.GetUserId(),
            request.DeliveryMode, request.Format, request.ProgramId, request.PlannedSessionCount, request.SessionDurationMinutes, request.SyllabusSummary), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateClassRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateClassCommand(
            id, request.Title, request.Level, request.TermId, request.TeacherUserId, request.Capacity, request.IsActive, User.GetUserId(),
            request.DeliveryMode, request.Format, request.ProgramId, request.PlannedSessionCount, request.SessionDurationMinutes, request.SyllabusSummary), ct))
            .ToActionResult();

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteClassCommand(id, User.GetUserId()), ct)).ToActionResult();

    [HttpPost("{id:int}/waitlist")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> JoinWaitlist(int id, [FromBody] EnrollRequest request, CancellationToken ct)
        => (await mediator.Send(new JoinClassWaitlistCommand(
            id, request.StudentUserId, User.GetUserId()), ct)).ToActionResult();

    [HttpGet("{id:int}/waitlist")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> ListWaitlist(int id, CancellationToken ct)
        => (await mediator.Send(new GetClassWaitlistQuery(id), ct)).ToActionResult();

    [HttpPost("{id:int}/enroll")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Enroll(int id, [FromBody] EnrollRequest request, CancellationToken ct)
        => (await mediator.Send(new EnrollStudentCommand(
            id, request.StudentUserId, User.GetUserId(), request.AsPendingPayment), ct))
            .ToActionResult();

    [HttpGet("{id:int}/enrollments")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> ListEnrollments(int id, [FromQuery] string? status, CancellationToken ct)
        => (await mediator.Send(new GetClassEnrollmentsQuery(id, status), ct)).ToActionResult();

    [HttpGet("enrollments/{enrollmentId:int}/audit")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> EnrollmentAudit(int enrollmentId, CancellationToken ct)
        => (await mediator.Send(new GetEnrollmentAuditQuery(enrollmentId), ct)).ToActionResult();

    [HttpPost("enrollments/{enrollmentId:int}/activate")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> ActivateEnrollment(int enrollmentId, [FromBody] EnrollmentNoteRequest? request, CancellationToken ct)
        => (await mediator.Send(new ChangeEnrollmentStatusCommand(
            enrollmentId, EnrollmentTransitionAction.Activate, User.GetUserId(), request?.Note), ct))
            .ToActionResult();

    [HttpPost("enrollments/{enrollmentId:int}/drop")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> DropEnrollment(int enrollmentId, [FromBody] EnrollmentNoteRequest? request, CancellationToken ct)
        => (await mediator.Send(new ChangeEnrollmentStatusCommand(
            enrollmentId, EnrollmentTransitionAction.Drop, User.GetUserId(), request?.Note), ct))
            .ToActionResult();

    [HttpPost("enrollments/{enrollmentId:int}/suspend")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> SuspendEnrollment(int enrollmentId, [FromBody] EnrollmentNoteRequest? request, CancellationToken ct)
        => (await mediator.Send(new ChangeEnrollmentStatusCommand(
            enrollmentId, EnrollmentTransitionAction.Suspend, User.GetUserId(), request?.Note), ct))
            .ToActionResult();

    [HttpPost("enrollments/{enrollmentId:int}/resume")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> ResumeEnrollment(int enrollmentId, [FromBody] EnrollmentNoteRequest? request, CancellationToken ct)
        => (await mediator.Send(new ChangeEnrollmentStatusCommand(
            enrollmentId, EnrollmentTransitionAction.Resume, User.GetUserId(), request?.Note), ct))
            .ToActionResult();

    [HttpPost("enrollments/{enrollmentId:int}/complete")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> CompleteEnrollment(int enrollmentId, [FromBody] EnrollmentNoteRequest? request, CancellationToken ct)
        => (await mediator.Send(new ChangeEnrollmentStatusCommand(
            enrollmentId, EnrollmentTransitionAction.Complete, User.GetUserId(), request?.Note), ct))
            .ToActionResult();

    [HttpPost("enrollments/{enrollmentId:int}/transfer")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> TransferEnrollment(
        int enrollmentId,
        [FromBody] TransferEnrollmentRequest request,
        CancellationToken ct)
        => (await mediator.Send(new TransferEnrollmentCommand(
            enrollmentId, request.TargetClassId, User.GetUserId(), request?.Note), ct))
            .ToActionResult();

    [HttpGet("{id:int}/schedules")]
    public async Task<IActionResult> Schedules(int id, CancellationToken ct)
        => (await mediator.Send(new GetClassSchedulesQuery(id), ct)).ToActionResult();

    [HttpPost("{id:int}/materials")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> LinkMaterial(int id, [FromBody] LinkMaterialRequest request, CancellationToken ct)
        => (await mediator.Send(new LinkClassMaterialCommand(id, request.LibraryItemId, User.GetUserId()), ct))
            .ToActionResult();
}

public record CreateClassRequest(string Title, string Level, int TermId, int? TeacherUserId, int Capacity = 10, string? DeliveryMode = null, string? Format = null, int? ProgramId = null, int? PlannedSessionCount = null, int? SessionDurationMinutes = null, string? SyllabusSummary = null);
public record UpdateClassRequest(string Title, string Level, int TermId, int? TeacherUserId, int Capacity, bool IsActive, string? DeliveryMode = null, string? Format = null, int? ProgramId = null, int? PlannedSessionCount = null, int? SessionDurationMinutes = null, string? SyllabusSummary = null);
public record EnrollRequest(int StudentUserId, bool AsPendingPayment = false);
public record EnrollmentNoteRequest(string? Note);
public record TransferEnrollmentRequest(int TargetClassId, string? Note);
public record LinkMaterialRequest(int LibraryItemId);
