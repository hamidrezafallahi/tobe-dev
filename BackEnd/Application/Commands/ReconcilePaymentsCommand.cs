using Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public record ReconcilePaymentsCommand(int CurrentUserId) : IRequest<ServiceResult<object>>;

public sealed class ReconcilePaymentsHandler(IUnitOfWork db, ISender sender) : IRequestHandler<ReconcilePaymentsCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(ReconcilePaymentsCommand request, CancellationToken ct)
    {
        var references = await db.PaymentTransactions.AsNoTracking()
            .Where(t => t.Status == "AwaitingVerification" && t.ProviderReference != null)
            .OrderBy(t => t.CreatedAt).Take(100).Select(t => t.ProviderReference!).ToListAsync(ct);
        var settled = 0;
        foreach (var reference in references)
        {
            var result = await sender.Send(new VerifyOnlinePaymentCommand(reference, true, request.CurrentUserId), ct);
            if (result.IsSuccess) settled++;
        }
        return ServiceResult<object>.Ok(new { examined = references.Count, settled });
    }
}
