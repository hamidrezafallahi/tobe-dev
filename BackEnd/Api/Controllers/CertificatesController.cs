using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Certificates;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CertificatesController(IMediator mediator) : ControllerBase
{
    private const string StaffRoles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}";

    /// <summary>P086 — issue Attendance certificate when Present+Excused % meets threshold.</summary>
    [HttpPost("attendance")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> IssueAttendance(
        [FromBody] IssueAttendanceCertificateRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new IssueAttendanceCertificateCommand(request.EnrollmentId, userId.Value), ct))
            .ToActionResult();
    }

    /// <summary>P087 — issue Completion certificate when Completed + attendance + final grade thresholds met.</summary>
    [HttpPost("completion")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> IssueCompletion(
        [FromBody] IssueCompletionCertificateRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new IssueCompletionCertificateCommand(request.EnrollmentId, userId.Value), ct))
            .ToActionResult();
    }

    [HttpGet]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> List(
        [FromQuery] int? classId,
        [FromQuery] int? enrollmentId,
        CancellationToken ct)
        => (await mediator.Send(new GetCertificatesQuery(classId, enrollmentId), ct)).ToActionResult();

    [HttpGet("eligibility")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Eligibility([FromQuery] int classId, CancellationToken ct)
        => (await mediator.Send(new GetCertificateEligibilityQuery(classId), ct)).ToActionResult();

    [HttpGet("completion-eligibility")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> CompletionEligibility([FromQuery] int classId, CancellationToken ct)
        => (await mediator.Send(new GetCompletionEligibilityQuery(classId), ct)).ToActionResult();

    /// <summary>P088 — public verify by serial code (optional payload hash). Limited fields only.</summary>
    [HttpGet("verify")]
    [AllowAnonymous]
    public async Task<IActionResult> Verify(
        [FromQuery] string serial,
        [FromQuery] string? hash = null,
        CancellationToken ct = default)
        => (await mediator.Send(new VerifyCertificateQuery(serial, hash), ct)).ToActionResult();

    [HttpGet("{id:int}/certificate.pdf")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Pdf(int id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetCertificatePdfQuery(id), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        return File(result.Data.Content, "application/pdf", result.Data.FileName);
    }

    [HttpGet("by-serial/{serial}/certificate.pdf")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> PdfBySerial(string serial, CancellationToken ct)
    {
        var result = await mediator.Send(new GetCertificatePdfBySerialQuery(serial), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        return File(result.Data.Content, "application/pdf", result.Data.FileName);
    }
}

public record IssueAttendanceCertificateRequest(int EnrollmentId);
public record IssueCompletionCertificateRequest(int EnrollmentId);
