using LanguageInstitute.Application.Features.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/payments/kartik/webhook")]
public sealed class PaymentWebhookController(ISender sender) : ControllerBase
{
    [HttpPost, AllowAnonymous, RequestSizeLimit(65536)]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var raw = await reader.ReadToEndAsync(ct);
        return (await sender.Send(new PaymentWebhookCommand(Request.Headers["Kartik-Signature"].ToString(), raw), ct)).ToActionResult();
    }
}
