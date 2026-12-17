using System.Text;
using System.Text.RegularExpressions;
using PhoneNumbers;

namespace LanguageInstitute.Application.Common.Identity;

public enum IdentityValueState { Missing, Invalid, Valid }

// Avoid accidental PII in record-generated ToString or exception messages.
public sealed class IdentityValue
{
    internal IdentityValue(IdentityValueState state, string? canonical = null)
        => (State, Canonical) = (state, canonical);
    public IdentityValueState State { get; }
    public string? Canonical { get; }
    public override string ToString() => State.ToString();
}

/// <summary>Pure candidate contract. Not wired to user writes or authentication in T02.2.</summary>
public static class IdentityNormalizer
{
    public const string PolicyVersion = "identity-v1-candidate";
    public const string DefaultRegion = "IR"; // Proposed; owner confirmation required before rollout.
    public const string PhoneMetadataPackageVersion = "9.0.45";
    private static readonly PhoneNumberUtil Phones = PhoneNumberUtil.GetInstance();
    private static readonly Regex LocalPart = new(
        @"^[a-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[a-z0-9!#$%&'*+/=?^_`{|}~-]+)*\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex DomainLabel = new(
        @"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static IdentityValue Email(string? raw)
    {
        if (raw is null) return new(IdentityValueState.Missing);
        if (raw.Length > 512) return new(IdentityValueState.Invalid);
        var trimmed = raw.Trim();
        if (trimmed.Length == 0) return new(IdentityValueState.Missing);
        // Conservative ASCII mailbox contract: no display name, quoted local part, Unicode
        // or alias rewriting. Existing nonconforming addresses need manual review, not repair.
        if (trimmed.Length > 256 || trimmed.Any(c => c > 127))
            return new(IdentityValueState.Invalid);
        var value = trimmed.ToLowerInvariant();
        var at = value.IndexOf('@');
        if (at <= 0 || at > 64 || at != value.LastIndexOf('@') || !LocalPart.IsMatch(value[..at]))
            return new(IdentityValueState.Invalid);
        var domain = value[(at + 1)..];
        if (domain.Length > 253 || !domain.Contains('.') || domain.Split('.').Any(x => !DomainLabel.IsMatch(x)))
            return new(IdentityValueState.Invalid);
        return new(IdentityValueState.Valid, value);
    }

    public static IdentityValue Phone(string? raw, string? countryCode = null)
    {
        if (raw is null) return new(IdentityValueState.Missing);
        if (raw.Length > 128) return new(IdentityValueState.Invalid);
        var trimmed = raw.Trim();
        if (trimmed.Length == 0) return new(IdentityValueState.Missing);
        var digits = new StringBuilder(trimmed.Length);
        int parentheses = 0;
        bool groupHasDigit = false;
        foreach (var ch in trimmed)
        {
            var c = ch is >= '\u06f0' and <= '\u06f9' ? (char)('0' + ch - '\u06f0')
                  : ch is >= '\u0660' and <= '\u0669' ? (char)('0' + ch - '\u0660') : ch;
            if (c is >= '0' and <= '9')
            {
                digits.Append(c);
                if (parentheses == 1) groupHasDigit = true;
            }
            else if (c == '+' && digits.Length == 0 && parentheses == 0 && ch == trimmed[0]) digits.Append(c);
            else if (c == '(' && parentheses == 0) { parentheses = 1; groupHasDigit = false; }
            else if (c == ')' && parentheses == 1 && groupHasDigit) parentheses = 0;
            else if (c is not (' ' or '-')) return new(IdentityValueState.Invalid);
        }
        if (parentheses != 0) return new(IdentityValueState.Invalid);
        var input = digits.ToString();
        if (input.StartsWith("00", StringComparison.Ordinal)) input = "+" + input[2..];
        bool international = input.StartsWith('+');
        var region = string.IsNullOrWhiteSpace(countryCode) ? DefaultRegion : countryCode.Trim().ToUpperInvariant();
        if (!international && !Phones.GetSupportedRegions().Contains(region))
            return new(IdentityValueState.Invalid);
        // Explicit national trunk prefix only; bare country-code or local subscriber number is ambiguous.
        if (!international && string.IsNullOrWhiteSpace(countryCode) &&
            (!input.StartsWith('0') || input.Length < 2 || input[1] == '0'))
            return new(IdentityValueState.Invalid);
        if (input.Length > 16) return new(IdentityValueState.Invalid);
        try
        {
            var number = Phones.Parse(input, region);
            if (!Phones.IsValidNumber(number) || (!international && !Phones.IsValidNumberForRegion(number, region)))
                return new(IdentityValueState.Invalid);
            var canonical = Phones.Format(number, PhoneNumberFormat.E164);
            // Do not accept international numbers that the parser silently repairs (e.g. +98(0)...).
            if (international && !string.Equals(input, canonical, StringComparison.Ordinal))
                return new(IdentityValueState.Invalid);
            // National trunk prefixes differ by country; libphonenumber owns country-aware parsing.
            return new(IdentityValueState.Valid, canonical);
        }
        catch (NumberParseException) { return new(IdentityValueState.Invalid); }
    }
}
