using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Application.Common.Identity;

/// <summary>Validate public lead contact numbers with the same numbering metadata as user accounts.
/// Preserve the historical local representation of Iranian mobiles for existing reception/SMS workflows.
/// Other numbers use E.164. No identity ownership is inferred from a contact number.</summary>
public static class PublicContactPhone
{
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) throw new DomainException("Mobile number is required.");
        if (raw.Length > 128) throw new DomainException("Use a valid phone number.");
        var input = string.Concat(raw.Trim().Select(c =>
            c is >= '\u06f0' and <= '\u06f9' ? (char)('0' + c - '\u06f0') :
            c is >= '\u0660' and <= '\u0669' ? (char)('0' + c - '\u0660') : c));
        // Older public forms accepted bare Iranian subscriber numbers and bare 98 country code.
        // Do not guess the country for other unprefixed inputs.
        var compact = input.Replace(" ", "").Replace("-", "");
        if (compact.Length == 10 && compact.StartsWith('9') && compact.All(char.IsAsciiDigit))
            input = "+98" + compact;
        else if (compact.Length == 12 && compact.StartsWith("989", StringComparison.Ordinal) && compact.All(char.IsAsciiDigit))
            input = "+" + compact;
        // The anonymous public forms explicitly accept the Iranian local 09xxxxxxxxx format.
        // Identity normalization otherwise requires an explicit region for national input.
        var mobileDigits = compact.Replace("(", "").Replace(")", "");
        var region = mobileDigits.Length == 11 && mobileDigits.StartsWith("09", StringComparison.Ordinal) &&
                     mobileDigits.All(char.IsAsciiDigit) ? "IR" : null;
        var normalized = IdentityNormalizer.Phone(input, region);
        if (normalized.State != IdentityValueState.Valid)
            throw new DomainException("Use a valid phone number.");
        var canonical = normalized.Canonical!;
        return canonical.StartsWith("+989", StringComparison.Ordinal) && canonical.Length == 13
            ? "0" + canonical[3..] : canonical;
    }
}
