using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using Xunit;

namespace LanguageInstitute.Tests;

public class FeePlanDomainTests
{
    [Fact]
    public void Program_plan_has_one_scope_and_supports_default_and_term_prices()
    {
        var plan = FeePlan.ForProgram(7, "Teens", 1200000m);
        Assert.Equal(7, plan.ProgramId);
        Assert.Null(plan.CourseId);
        Assert.Null(plan.ClassId);
        Assert.Null(plan.TermId);
        Assert.Equal("IRR", plan.Currency);
        var termPlan = FeePlan.ForProgram(7, "Winter", 1500000m, termId: 3);
        Assert.Equal(3, termPlan.TermId);
        termPlan.Update("Winter revised", 1600000m);
        Assert.Equal(7, termPlan.ProgramId);
        Assert.Equal(3, termPlan.TermId);
        Assert.Equal(1600000m, termPlan.Amount);
        Assert.Throws<DomainException>(() => FeePlan.ForProgram(0, "Invalid", 1m));
        Assert.Throws<DomainException>(() => FeePlan.ForProgram(7, "Invalid", 1m, termId: 0));
        Assert.Throws<DomainException>(() => FeePlan.ForProgram(7, "Invalid", -1m));
        Assert.Throws<DomainException>(() => FeePlan.ForProgram(7, "Invalid", 1m, currency: "USD"));
    }

    [Fact]
    public void P053_Course_plan_defaults_to_irr()
    {
        var plan = FeePlan.ForCourse(1, "General B1", 1_500_000m);
        Assert.Equal("IRR", plan.Currency);
        Assert.Equal(1_500_000m, plan.Amount);
        Assert.Equal(1, plan.CourseId);
        Assert.Null(plan.ClassId);
        Assert.Null(plan.TermId);
    }

    [Fact]
    public void P053_Class_plan_stores_term()
    {
        var plan = FeePlan.ForClass(9, "B1 morning", 2_000_000m, termId: 3);
        Assert.Equal(9, plan.ClassId);
        Assert.Equal(3, plan.TermId);
        Assert.Null(plan.CourseId);
    }

    [Fact]
    public void P053_Negative_amount_is_rejected()
    {
        Assert.Throws<DomainException>(() => FeePlan.ForCourse(1, "Bad", -1m));
    }

    [Fact]
    public void P053_Empty_title_is_rejected()
    {
        Assert.Throws<DomainException>(() => FeePlan.ForClass(1, "  ", 10m));
    }

    [Fact]
    public void P053_Non_irr_currency_is_rejected()
    {
        var ex = Assert.Throws<DomainException>(() =>
            FeePlan.ForCourse(1, "USD plan", 10m, currency: "USD"));
        Assert.Contains("IRR", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void P053_Update_changes_amount()
    {
        var plan = FeePlan.ForCourse(1, "General B1", 1_000_000m);
        plan.Update("General B1", 1_200_000m);
        Assert.Equal(1_200_000m, plan.Amount);
    }
}
