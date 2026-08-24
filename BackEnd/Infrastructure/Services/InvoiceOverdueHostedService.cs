using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>P056 — hourly overdue sweep. Not registered in Testing.</summary>
public class InvoiceOverdueHostedService(
    IServiceScopeFactory scopes,
    ILogger<InvoiceOverdueHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var marked = await InvoiceOverdueSweep.ApplyAsync(db, today, stoppingToken);
                if (marked > 0)
                    logger.LogInformation("Marked {Count} invoices overdue.", marked);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Invoice overdue sweep failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
