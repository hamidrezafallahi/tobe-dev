namespace LanguageInstitute.Application.Common.Identity;

/// <summary>Candidate identity policy for new accounts. Call only under the shared Users write scope.
/// No persistent pending claims or ownership proof are created here.</summary>
public static class IdentityReservation
{
    public static bool IsInternalEmail(string? canonical)
        => canonical?.EndsWith("@guest.invalid", StringComparison.Ordinal) == true
           || canonical is "director@institute.local" or "developer@institute.local"
               or "staff@institute.local" or "teacher@institute.local" or "student@institute.local";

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
