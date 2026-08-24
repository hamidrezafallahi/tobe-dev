using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public static class InvoiceOverdueSweep
{
    public static async Task<int> ApplyAsync(
        IUnitOfWork db,
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var rows = await db.Invoices
            .Where(i =>
                (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid)
                && i.DueDate < today)
            .ToListAsync(cancellationToken);

        var marked = 0;
        foreach (var invoice in rows)
        {
            if (invoice.MarkOverdueIfPastDue(today))
                marked++;
        }

        if (marked > 0)
            await db.SaveChangesAsync(cancellationToken);

        return marked;
    }
}


