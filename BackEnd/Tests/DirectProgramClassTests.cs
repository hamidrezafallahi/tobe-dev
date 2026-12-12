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
    public void Legacy_free_class_remains_compatible()
    {
        var cls = CourseClass.Create("Legacy", "B1", 1);
        Assert.Null(cls.ProgramId);
        Assert.Null(cls.PlannedSessionCount);
        Assert.Null(cls.SessionDurationMinutes);
    }
}
