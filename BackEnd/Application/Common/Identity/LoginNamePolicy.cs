using System.Text.RegularExpressions;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Common.Identity;

/// <summary>Format/checksum validation, not proof of nationality or ownership.</summary>
public static class LoginNamePolicy
{
    private static readonly Regex ForeignName = new(
        @"\A[a-z0-9][a-z0-9._-]{2,63}\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static string Normalize(string raw) => string.Concat(raw.Trim().Select(c =>
        c is >= '\u06f0' and <= '\u06f9' ? (char)('0' + c - '\u06f0') :
        c is >= '\u0660' and <= '\u0669' ? (char)('0' + c - '\u0660') : c)).ToLowerInvariant();

    public static bool IsIranianNationalCode(string value)
    {
        if (value.Length != 10 || value.Any(c => c is < '0' or > '9') ||
            value.All(c => c == value[0])) return false;
        int sum = 0;
        for (int i = 0; i < 9; i++) sum += (value[i] - '0') * (10 - i);
        int remainder = sum % 11;
        return value[9] - '0' == (remainder < 2 ? remainder : 11 - remainder);
    }

    public static IdentityValue Username(string? raw, bool isForeignNational)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new(IdentityValueState.Missing);
        if (raw.Length > 128) return new(IdentityValueState.Invalid);
        var value = Normalize(raw);
        // Keep manual usernames separate from the numeric national-ID/phone namespace.
        bool valid = isForeignNational
            ? ForeignName.IsMatch(value) && value.Any(c => c is >= 'a' and <= 'z')
            : IsIranianNationalCode(value);
        return valid ? new(IdentityValueState.Valid, value) : new(IdentityValueState.Invalid);
    }

    // Call under the common Users write lock. Deleted accounts do not reserve usernames.
    public static Task<bool> IsTakenAsync(IUnitOfWork db, string username, int? excludeId, CancellationToken ct)
        => db.Users.AnyAsync(u => !u.IsDeleted && u.Username == username &&
            (excludeId == null || u.Id != excludeId), ct);
}
