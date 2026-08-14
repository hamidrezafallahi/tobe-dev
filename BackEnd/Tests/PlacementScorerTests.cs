using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Xunit;

namespace LanguageInstitute.Tests;

public class PlacementScorerTests
{
    [Fact]
    public void P027_Zero_score_is_PreA1()
    {
        Assert.Equal("Pre-A1", PlacementScorer.Recommend(0, 4));
    }

    [Fact]
    public void P027_Perfect_score_is_C2()
    {
        Assert.Equal("C2", PlacementScorer.Recommend(4, 4));
        Assert.True(CefrLevels.IsValid(PlacementScorer.Recommend(4, 4)));
    }

    [Fact]
    public void P027_Half_score_maps_to_mid_cefr()
    {
        var level = PlacementScorer.Recommend(2, 4);
        Assert.Equal("B1", level);
    }
}
