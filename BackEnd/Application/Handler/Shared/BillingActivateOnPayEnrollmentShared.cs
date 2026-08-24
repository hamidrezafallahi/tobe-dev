using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

internal static class ActivateOnPayEnrollment
{
    public static async Task TryActivateAsync(
        IUnitOfWork db,
        Invoice invoice,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        if (invoice.Status != InvoiceStatus.Paid || invoice.EnrollmentId is not int enrollmentId)
            return;

        var enrollment = await db.ClassEnrollments
            .Include(e => e.Class)
            .Include(e => e.StatusChanges)
            .FirstOrDefaultAsync(e => e.Id == enrollmentId, cancellationToken);
        if (enrollment is null || enrollment.Status != EnrollmentStatus.PendingPayment)
            return;

        var activeCount = await db.ClassEnrollments.CountAsync(
            e => e.ClassId == enrollment.ClassId
                 && e.Id != enrollment.Id
                 && e.Status == EnrollmentStatus.Active,
            cancellationToken);
        if (activeCount >= enrollment.Class.Capacity)
            return;

        enrollment.Activate(currentUserId, "Activated on invoice paid");
    }
}


