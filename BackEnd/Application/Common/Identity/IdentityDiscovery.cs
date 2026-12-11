namespace LanguageInstitute.Application.Common.Identity;

// Input deliberately has no public identity-bearing ToString implementation.
public sealed class IdentityInput(string? email, string? phone, bool isActive, bool isDeleted)
{
    public string? Email { get; } = email;
    public string? Phone { get; } = phone;
    public bool IsActive { get; } = isActive;
    public bool IsDeleted { get; } = isDeleted;
}

public sealed record IdentityCounts(int Null, int Blank, int Invalid, int Valid, int Changed);
public sealed record AccountCounts(string State, int Total, int DeletedActiveFlag, IdentityCounts Email, IdentityCounts Phone);
public sealed record CollisionCounts(int Groups, int AffectedRows, int GroupsWithDeleted, int GroupsWithInactive, int CrossStateGroups, int DistinctRawVariantGroups);
public sealed record IdentityDiscoveryReport(string Policy, string Region, string PhoneMetadataVersion, int Scanned,
    IReadOnlyList<AccountCounts> States, CollisionCounts RawEmail, CollisionCounts CanonicalEmail,
    CollisionCounts RawPhone, CollisionCounts CanonicalPhone);

/// <summary>Bounded, one-pass aggregate; no raw identifiers/IDs in the output.
/// Caller owns a read-only consistent snapshot. Any failure/cancellation throws; never returns partial counts.</summary>
public static class IdentityDiscovery
{
    private sealed class Counter
    {
        public int Null, Blank, Invalid, Valid, Changed;
        public IdentityCounts Freeze() => new(Null, Blank, Invalid, Valid, Changed);
        public void Add(string? raw, IdentityValue value, bool required)
        {
            if (raw is null) Null++;
            else if (string.IsNullOrWhiteSpace(raw)) Blank++;
            if (value.State == IdentityValueState.Invalid || (required && value.State == IdentityValueState.Missing)) Invalid++;
            if (value.State == IdentityValueState.Valid)
            {
                Valid++;
                if (!string.Equals(raw, value.Canonical, StringComparison.Ordinal)) Changed++;
            }
        }
    }
    private sealed class Group(string raw)
    {
        public string FirstRaw { get; } = raw;
        public int Count, Mask;
        public bool Variants;
        public void Add(string raw, int state)
        {
            Count++; Mask |= 1 << state;
            Variants |= !string.Equals(raw, FirstRaw, StringComparison.Ordinal);
        }
    }
    private static void Add(Dictionary<string, Group> groups, string key, string raw, int state)
    {
        if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new(raw));
        group.Add(raw, state);
    }
    private static CollisionCounts Summarize(Dictionary<string, Group> groups)
    {
        int n=0, rows=0, deleted=0, inactive=0, cross=0, variants=0;
        foreach (var g in groups.Values)
        {
            if (g.Count < 2) continue;
            n++; rows += g.Count;
            if ((g.Mask & 4) != 0) deleted++;
            if ((g.Mask & 2) != 0) inactive++;
            if ((g.Mask & (g.Mask - 1)) != 0) cross++;
            if (g.Variants) variants++;
        }
        return new(n, rows, deleted, inactive, cross, variants);
    }
    public static IdentityDiscoveryReport Build(IEnumerable<IdentityInput> rows, int maxRows = 100_000,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (maxRows is < 1 or > 100_000) throw new ArgumentOutOfRangeException(nameof(maxRows));
        var email = new[] { new Counter(), new Counter(), new Counter() };
        var phone = new[] { new Counter(), new Counter(), new Counter() };
        var total = new int[3];
        int scanned=0, deletedActive=0;
        var rawEmail = new Dictionary<string, Group>(StringComparer.Ordinal);
        var canonicalEmail = new Dictionary<string, Group>(StringComparer.Ordinal);
        var rawPhone = new Dictionary<string, Group>(StringComparer.Ordinal);
        var canonicalPhone = new Dictionary<string, Group>(StringComparer.Ordinal);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++scanned > maxRows) throw new InvalidOperationException("Identity report row capacity exceeded.");
            int state = row.IsDeleted ? 2 : row.IsActive ? 0 : 1;
            total[state]++;
            if (row.IsDeleted && row.IsActive) deletedActive++;
            var e = IdentityNormalizer.Email(row.Email);
            var p = IdentityNormalizer.Phone(row.Phone);
            email[state].Add(row.Email, e, required: true);
            phone[state].Add(row.Phone, p, required: false);
            // Exact raw duplicates include malformed nonblank values within storage limits.
            // Oversized input is outside baseline DB column constraints; reject instead of truncating.
            if (row.Email?.Length > 512 || row.Phone?.Length > 128)
                throw new InvalidOperationException("Identity report input exceeds bounded storage contract.");
            if (!string.IsNullOrWhiteSpace(row.Email)) Add(rawEmail, row.Email, row.Email, state);
            if (!string.IsNullOrWhiteSpace(row.Phone)) Add(rawPhone, row.Phone, row.Phone, state);
            if (e.State == IdentityValueState.Valid) Add(canonicalEmail, e.Canonical!, row.Email!, state);
            if (p.State == IdentityValueState.Valid) Add(canonicalPhone, p.Canonical!, row.Phone!, state);
        }
        cancellationToken.ThrowIfCancellationRequested();
        string[] labels = ["active", "inactive", "deleted"];
        var states = Enumerable.Range(0, 3).Select(i => new AccountCounts(labels[i], total[i], i == 2 ? deletedActive : 0,
            email[i].Freeze(), phone[i].Freeze())).ToArray();
        return new(IdentityNormalizer.PolicyVersion, IdentityNormalizer.DefaultRegion, IdentityNormalizer.PhoneMetadataPackageVersion,
            scanned, states, Summarize(rawEmail), Summarize(canonicalEmail), Summarize(rawPhone), Summarize(canonicalPhone));
    }
}
