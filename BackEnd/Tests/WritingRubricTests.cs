using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using Xunit;

namespace LanguageInstitute.Tests;

public class WritingRubricTests
{
    [Fact]
    public void P045_Three_criteria_average_is_the_score()
    {
        Assert.Equal(8, WritingRubric.Combine(8, 7, 9));
        Assert.Equal(10, WritingRubric.Combine(10, 10, 10));
        Assert.Equal(0, WritingRubric.Combine(0, 0, 0));
    }

    [Fact]
    public void P045_Criterion_must_be_within_max_score()
    {
        WritingRubric.EnsureValid(8, 7, 9, 10);
        Assert.Throws<DomainException>(() => WritingRubric.EnsureValid(11, 7, 9, 10));
        Assert.Throws<DomainException>(() => WritingRubric.EnsureValid(-1, 0, 0, 10));
    }
}
