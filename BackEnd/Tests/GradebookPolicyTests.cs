using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using Xunit;

namespace LanguageInstitute.Tests;

public class GradebookPolicyTests
{
    [Fact]
    public void P042_Default_weights_match_domain()
    {
        Assert.Equal(20, GradebookPolicy.AttendancePercent);
        Assert.Equal(40, GradebookPolicy.HomeworkPercent);
        Assert.Equal(40, GradebookPolicy.QuizzesPercent);
        Assert.Equal(100, GradebookPolicy.AttendancePercent + GradebookPolicy.HomeworkPercent + GradebookPolicy.QuizzesPercent);
    }

    [Fact]
    public void P042_Perfect_components_yield_100()
    {
        Assert.Equal(100, GradebookPolicy.Combine(100, 100, 100));
    }

    [Fact]
    public void P042_Attendance_only_is_20_percent()
    {
        Assert.Equal(20, GradebookPolicy.Combine(100, 0, 0));
    }

    [Fact]
    public void P042_Homework_only_is_40_percent()
    {
        Assert.Equal(40, GradebookPolicy.Combine(0, 100, 0));
    }

    [Fact]
    public void P042_Missing_categories_count_as_zero()
    {
        Assert.Equal(32, GradebookPolicy.Combine(null, 80, null));
    }

    [Fact]
    public void P042_Item_percent_scales_to_100()
    {
        Assert.Equal(80, GradebookPolicy.ItemPercent(8, 10));
        Assert.Equal(0, GradebookPolicy.ItemPercent(0, 10));
        Assert.Equal(100, GradebookPolicy.ItemPercent(10, 10));
    }

    [Fact]
    public void P043_Custom_weights_apply_in_combine()
    {
        Assert.Equal(40, GradebookPolicy.Combine(null, 80, null, 10, 50, 40));
    }

    [Fact]
    public void P043_Weights_must_sum_to_100()
    {
        Assert.Throws<DomainException>(() =>
            GradebookWeightPolicy.EnsureValid(10, 10, 10));
        Assert.Throws<DomainException>(() =>
            GradebookWeightPolicy.EnsureValid(-1, 50, 51));
        GradebookWeightPolicy.EnsureValid(10, 50, 40);
    }
}
