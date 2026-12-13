using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using Xunit;

namespace LanguageInstitute.Tests;

public class DirectProgramClassTests
{
    [Fact]
    public void Direct_class_owns_level_and_session_plan()
    {
        var a = CourseClass.Create("Teen A1", "A1", 1, programId: 7,
            plannedSessionCount: 24, sessionDurationMinutes: 90);
        var b = CourseClass.Create("Teen A2", "A2", 1, programId: 7,
            plannedSessionCount: 30, sessionDurationMinutes: 60);
        Assert.Equal(7, a.ProgramId);
        Assert.Equal(a.ProgramId, b.ProgramId);
        Assert.Null(a.CourseId);
        Assert.Null(b.CourseId);
        Assert.Equal("A1", a.Level);
        Assert.Equal("A2", b.Level);
        Assert.Equal(24, a.PlannedSessionCount);
        Assert.Equal(30, b.PlannedSessionCount);
        Assert.Equal(60, b.SessionDurationMinutes);
    }

    [Theory]
    [InlineData(0, 90)]
    [InlineData(24, 14)]
    [InlineData(24, 241)]
    public void Invalid_plan_is_rejected(int count, int minutes)
    {
        Assert.Throws<DomainException>(() => CourseClass.Create("Teen", "A2", 1,
            programId: 7, plannedSessionCount: count, sessionDurationMinutes: minutes));
    }

    [Fact]
    public void Direct_class_requires_an_explicit_plan()
    {
        Assert.Throws<DomainException>(() => CourseClass.Create("Teen", "A2", 1, programId: 7));
    }

    [Fact]
    public void Edit_plan_preserves_program_and_omitted_values()
    {
        var cls = CourseClass.Create("Teen", "A2", 1, programId: 7,
            plannedSessionCount: 24, sessionDurationMinutes: 90);
        cls.UpdateSessionPlan(null, 30, null);
        Assert.Equal(7, cls.ProgramId);
        Assert.Equal(30, cls.PlannedSessionCount);
        Assert.Equal(90, cls.SessionDurationMinutes);
        Assert.Throws<DomainException>(() => cls.UpdateSessionPlan(8, 30, 60));
        Assert.Throws<DomainException>(() => cls.UpdateSessionPlan(null, 0, 60));
        Assert.Throws<DomainException>(() => cls.UpdateSessionPlan(null, 30, 241));
        Assert.Equal(7, cls.ProgramId);
        Assert.Equal(30, cls.PlannedSessionCount);
        Assert.Equal(90, cls.SessionDurationMinutes);
    }

    [Fact]
    public void Assign_free_class_requires_complete_plan()
    {
        var cls = CourseClass.Create("Legacy", "B1", 1);
        Assert.Throws<DomainException>(() => cls.UpdateSessionPlan(7, 24, null));
        Assert.Null(cls.ProgramId);
        cls.UpdateSessionPlan(7, 24, 90);
        Assert.Equal(7, cls.ProgramId);
        Assert.Null(cls.CourseId);
    }

    [Fact]
    public void Class_syllabus_is_independent_and_can_be_explicitly_cleared()
    {
        var cls = CourseClass.Create("Teen", "A2", 1, programId: 7,
            plannedSessionCount: 24, sessionDurationMinutes: 90, syllabusSummary: "  Unit 1  ");
        Assert.Equal("Unit 1", cls.SyllabusSummary);
        cls.UpdateSyllabus(null);
        Assert.Equal("Unit 1", cls.SyllabusSummary);
        Assert.Throws<DomainException>(() => cls.UpdateSyllabus(new string('x', 2001)));
        Assert.Equal("Unit 1", cls.SyllabusSummary);
        cls.UpdateSyllabus("Unit 2");
        Assert.Equal("Unit 2", cls.SyllabusSummary);
        cls.UpdateSyllabus("");
        Assert.Null(cls.SyllabusSummary);
    }

    [Fact]
    public void Legacy_free_class_remains_compatible()
    {
        var cls = CourseClass.Create("Legacy", "B1", 1);
        Assert.Null(cls.ProgramId);
        Assert.Null(cls.PlannedSessionCount);
        Assert.Null(cls.SessionDurationMinutes);
    }
}
