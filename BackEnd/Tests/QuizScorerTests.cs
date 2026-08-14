using LanguageInstitute.Domain.Entities;
using Xunit;

namespace LanguageInstitute.Tests;

public class QuizScorerTests
{
    [Fact]
    public void P040_Perfect_score_equals_max()
    {
        Assert.Equal(10, QuizScorer.Compute(2, 2, 10));
    }

    [Fact]
    public void P040_Half_correct_rounds_to_half_max()
    {
        Assert.Equal(5, QuizScorer.Compute(1, 2, 10));
    }

    [Fact]
    public void P040_Two_of_three_rounds_away_from_zero()
    {
        Assert.Equal(7, QuizScorer.Compute(2, 3, 10));
    }

    [Fact]
    public void P040_Score_stays_within_zero_and_max()
    {
        Assert.Equal(0, QuizScorer.Compute(0, 4, 10));
        Assert.Equal(10, QuizScorer.Compute(9, 4, 10));
        Assert.Equal(0, QuizScorer.Compute(-1, 4, 10));
    }
}
