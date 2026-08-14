using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
public class InvoicesController(IMediator mediator) : ControllerBase
{
    [HttpGet("billing-policy")]
    public async Task<IActionResult> BillingPolicy(CancellationToken ct)
        => (await mediator.Send(new GetBillingPolicyQuery(), ct)).ToActionResult();

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? classId,
        [FromQuery] int? enrollmentId,
        [FromQuery] int? studentUserId,
        [FromQuery] string? status,
        [FromQuery] string? q,
        [FromQuery] bool unpaid = false,
        CancellationToken ct = default)
        => (await mediator.Send(new GetInvoicesQuery(classId, enrollmentId, studentUserId, status, q, unpaid), ct))
            .ToActionResult();

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetInvoiceByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Issue([FromBody] IssueInvoiceRequest body, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new IssueInvoiceFromEnrollmentCommand(
            body.EnrollmentId, body.DueDate, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/payments")]
    public async Task<IActionResult> RecordPayment(
        int id,
        [FromBody] RecordPaymentRequest body,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new RecordInvoicePaymentCommand(
            id,
            body.Amount,
            body.Method ?? "",
            body.ReferenceCode,
            body.PaidAt,
            userId.Value), ct)).ToActionResult();
    }

    [HttpPost("overdue-sweep")]
    public async Task<IActionResult> SweepOverdue(CancellationToken ct)
        => (await mediator.Send(new SweepOverdueInvoicesCommand(), ct)).ToActionResult();

    [HttpGet("{id:int}/payments/{paymentId:int}/receipt.pdf")]
    public async Task<IActionResult> ReceiptPdf(int id, int paymentId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetPaymentReceiptPdfQuery(id, paymentId), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        return File(result.Data.Content, "application/pdf", result.Data.FileName);
    }

    [HttpGet("{id:int}/invoice.pdf")]
    public async Task<IActionResult> InvoicePdf(int id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetInvoicePdfQuery(id), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        return File(result.Data.Content, "application/pdf", result.Data.FileName);
    }
}
