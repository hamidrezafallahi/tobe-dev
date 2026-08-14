using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Common.Authorization;

/// <summary>INV-32 — student may view class-scoped content only when enrolled in that class.</summary>
internal static class ClassContentAccess
{
    public static async Task<List<int>> GetStudentViewerClassIdsAsync(
        IAppDbContext db,
        int studentUserId,
        CancellationToken cancellationToken)
        => await db.ClassEnrollments
            .Where(e => e.StudentUserId == studentUserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended))
            .Select(e => e.ClassId)
            .ToListAsync(cancellationToken);
}
