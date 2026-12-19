using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace Api.Controllers;

[ApiController]
[Route("api/payment-providers")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Developer}")]
public sealed class PaymentProvidersController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => (await sender.Send(new GetPaymentProviders(), ct)).ToActionResult();
    [HttpPost("reconcile")]
    public async Task<IActionResult> Reconcile(CancellationToken ct)
    {
        if (User.GetUserId() is not int userId) return Unauthorized();
        return (await sender.Send(new ReconcilePaymentsCommand(userId), ct)).ToActionResult();
    }
    [HttpPut("{key}")]
    public async Task<IActionResult> Configure(string key, ProviderConfiguration body, CancellationToken ct)
    {
        if (User.GetUserId() is not int userId) return Unauthorized();
        return (await sender.Send(new ConfigurePaymentProvider(key,
            JsonSerializer.Serialize(new PaymentProviderCredentials(body.ApiKey, body.WebhookSecret)), body.Enabled, userId), ct)).ToActionResult();
    }
}

public record ProviderConfiguration(string ApiKey, string WebhookSecret, bool Enabled);
