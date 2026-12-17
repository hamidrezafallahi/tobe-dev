using LanguageInstitute.Application.Common.Identity;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class InternationalPhoneNormalizationTests
{
    [Theory]
    [InlineData("2025550123", "US", "+12025550123")]
    [InlineData("020 7946 0018", "GB", "+442079460018")]
    [InlineData("+44 20 7946 0018", "US", "+442079460018")]
    [InlineData("۰۰۴۴۲۰۷۹۴۶۰۰۱۸", "GB", "+442079460018")]
    public void Normalizes_with_explicit_country_context(string input, string country, string expected)
    {
        var result = IdentityNormalizer.Phone(input, country);
        Assert.Equal(IdentityValueState.Valid, result.State);
        Assert.Equal(expected, result.Canonical);
    }

    [Fact]
    public void Rejects_unknown_region_for_national_input()
        => Assert.Equal(IdentityValueState.Invalid, IdentityNormalizer.Phone("2025550123", "XX").State);
}
