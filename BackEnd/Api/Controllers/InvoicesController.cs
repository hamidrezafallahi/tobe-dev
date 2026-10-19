using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class InvoicesController(IMediator mediator) : ControllerBase
{
    private const string StaffRoles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}";

    [HttpGet("billing-policy")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> BillingPolicy(CancellationToken ct)
        => (await mediator.Send(new GetBillingPolicyQuery(), ct)).ToActionResult();

    [HttpGet("mine")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetMyInvoicesQuery(userId.Value), ct)).ToActionResult();
    }

    /// <summary>Student self-service: is online payment available?</summary>
    [HttpGet("mine/policy")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> MyPolicy(CancellationToken ct)
        => (await mediator.Send(new GetBillingPolicyQuery(), ct)).ToActionResult();

    /// <summary>Student pays their own invoice through the online gateway (sandbox until a PSP is configured).</summary>
    [HttpPost("mine/{id:int}/gateway/start")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> StartMyGateway(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new StartOnlinePaymentCommand(id, null, userId.Value, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("mine/gateway/verify")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> VerifyMyGateway([FromBody] VerifyOnlinePaymentRequest body, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new VerifyOnlinePaymentCommand(body.Authority ?? "", body.Success, userId.Value, userId.Value), ct)).ToActionResult();
    }

    [HttpGet("mine/{id:int}/invoice.pdf")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> MyInvoicePdf(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new GetInvoicePdfQuery(id, userId.Value), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        return File(result.Data.Content, "application/pdf", result.Data.FileName);
    }

    [HttpGet("mine/{id:int}/payments/{paymentId:int}/receipt.pdf")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> MyReceiptPdf(int id, int paymentId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new GetPaymentReceiptPdfQuery(id, paymentId, userId.Value), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        return File(result.Data.Content, "application/pdf", result.Data.FileName);
    }

    [HttpGet]
    [Authorize(Roles = StaffRoles)]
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

    [HttpGet("revenue")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Developer}")]
    public async Task<IActionResult> TermRevenue(
        [FromQuery] int termId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken ct = default)
        => (await mediator.Send(new GetTermRevenueQuery(termId, from, to), ct)).ToActionResult();

    [HttpPost("{id:int}/gateway/start")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> StartGateway(
        int id,
        [FromBody] StartOnlinePaymentRequest? body,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new StartOnlinePaymentCommand(
            id,
            body?.Amount,
            userId.Value), ct)).ToActionResult();
    }

    [HttpPost("gateway/verify")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> VerifyGateway(
        [FromBody] VerifyOnlinePaymentRequest body,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new VerifyOnlinePaymentCommand(
            body.Authority ?? "",
            body.Success,
            userId.Value), ct)).ToActionResult();
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetInvoiceByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Issue([FromBody] IssueInvoiceRequest body, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new IssueInvoiceFromEnrollmentCommand(
            body.EnrollmentId, body.DueDate, userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/payments")]
    [Authorize(Roles = StaffRoles)]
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

    [HttpPut("{id:int}/discount")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> ApplyDiscount(
        int id,
        [FromBody] ApplyInvoiceDiscountRequest body,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new ApplyInvoiceDiscountCommand(
            id,
            body.DiscountAmount,
            body.Reason,
            userId.Value), ct)).ToActionResult();
    }

    [HttpPost("{id:int}/void")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> Void(
        int id,
        [FromBody] VoidInvoiceRequest body,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new VoidInvoiceCommand(
            id,
            body.Reason ?? "",
            userId.Value), ct)).ToActionResult();
    }

    [HttpPost("overdue-sweep")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> SweepOverdue(CancellationToken ct)
        => (await mediator.Send(new SweepOverdueInvoicesCommand(), ct)).ToActionResult();

    [HttpGet("{id:int}/payments/{paymentId:int}/receipt.pdf")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> ReceiptPdf(int id, int paymentId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetPaymentReceiptPdfQuery(id, paymentId), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        return File(result.Data.Content, "application/pdf", result.Data.FileName);
    }

    [HttpGet("{id:int}/invoice.pdf")]
    [Authorize(Roles = StaffRoles)]
    public async Task<IActionResult> InvoicePdf(int id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetInvoicePdfQuery(id), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();
        return File(result.Data.Content, "application/pdf", result.Data.FileName);
    }
}
