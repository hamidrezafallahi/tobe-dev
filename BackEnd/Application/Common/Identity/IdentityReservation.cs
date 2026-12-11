using LanguageInstitute.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Common.Identity;

public enum IdentityConflict { None, Email, Phone, CapacityExceeded }

/// <summary>Candidate identity policy for new accounts. Call only under the shared Users write scope.
/// No persistent pending claims or ownership proof are created here.</summary>
public static class IdentityReservation
{
    private const int MaxRows = 100_000;

    public static bool IsInternalEmail(string canonical)
        => canonical.EndsWith("@guest.invalid", StringComparison.Ordinal)
           || canonical is "director@institute.local" or "developer@institute.local"
               or "staff@institute.local" or "teacher@institute.local" or "student@institute.local";

    public static async Task<IdentityConflict> CheckAsync(IUnitOfWork db, string? email, string? phone,
        int? excludeUserId, CancellationToken ct)
    {
        // IUserRepository implements IQueryable directly over DbSet. Do not use Query(),
        // which appends an explicit IsDeleted filter even when IgnoreQueryFilters is called.
        var query = db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => excludeUserId == null || u.Id != excludeUserId)
            .Select(u => new { u.Email, u.Phone }).Take(MaxRows + 1);
        // Temporary bounded legacy scan: canonical comparisons also reserve pre-migration variants.
        // Replace with indexed canonical lookups after reviewed migration; never log row values.
        int count = 0;
        bool phoneConflict = false;
        await foreach (var row in query.AsAsyncEnumerable().WithCancellation(ct))
        {
            if (++count > MaxRows) return IdentityConflict.CapacityExceeded;
            if (email is not null && string.Equals(row.Email.Trim().ToLowerInvariant(), email, StringComparison.Ordinal))
                return IdentityConflict.Email;
            if (phone is not null && string.Equals(IdentityNormalizer.Phone(row.Phone).Canonical, phone, StringComparison.Ordinal))
                phoneConflict = true;
        }
        return phoneConflict ? IdentityConflict.Phone : IdentityConflict.None;
    }

    // Existing legacy values are not rewritten by a profile edit. Accept exact trimmed echoes,
    // or two valid inputs that resolve to the same canonical identity, without saving either.
    public static bool IsSamePhone(string? current, string? proposed)
    {
        if (string.Equals(current, string.IsNullOrWhiteSpace(proposed) ? null : proposed.Trim(), StringComparison.Ordinal))
            return true;
        var a = IdentityNormalizer.Phone(current);
        var b = IdentityNormalizer.Phone(proposed);
        return a.State == IdentityValueState.Valid && b.State == IdentityValueState.Valid
            && string.Equals(a.Canonical, b.Canonical, StringComparison.Ordinal);
    }
}
