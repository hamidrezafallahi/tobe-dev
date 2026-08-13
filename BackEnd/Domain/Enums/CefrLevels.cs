using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Enums;

/// <summary>DOMAIN §13 CEFR code list for Course.LevelCode and CourseClass.Level.</summary>
public static class CefrLevels
{
    public static readonly IReadOnlyList<string> Codes =
    [
        "Pre-A1", "A1", "A1+", "A2", "A2+", "B1", "B1+", "B2", "B2+", "C1", "C2"
    ];

    private static readonly Dictionary<string, string> CanonicalByKey = BuildMap();

    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new DomainException("Level is required.");
        if (!TryNormalize(raw, out var code))
            throw new DomainException($"Level must be one of: {string.Join(", ", Codes)}.");
        return code;
    }

    public static bool TryNormalize(string? raw, out string code)
    {
        code = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return false;
        return CanonicalByKey.TryGetValue(Key(raw), out code!);
    }

    public static bool IsValid(string? raw) => TryNormalize(raw, out _);

    private static Dictionary<string, string> BuildMap()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var code in Codes)
            map[Key(code)] = code;

        map["A1PLUS"] = "A1+";
        map["A2PLUS"] = "A2+";
        map["B1PLUS"] = "B1+";
        map["B2PLUS"] = "B2+";
        return map;
    }

    private static string Key(string raw)
    {
        var s = raw.Trim().ToUpperInvariant()
            .Replace("PLUS", "+", StringComparison.Ordinal)
            .Replace(" ", "", StringComparison.Ordinal)
            .Replace("_", "", StringComparison.Ordinal)
            .Replace("-", "", StringComparison.Ordinal);
        return s;
    }
}
