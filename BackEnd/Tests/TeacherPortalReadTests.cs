using Api.AgentInterface;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class TeacherPortalReadTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    public TeacherPortalReadTests(InstituteApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Assigned_class_is_required_for_every_child_resource_and_grades_are_canonical()
    {
        using var rest = _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var marker = "teacher-" + Guid.NewGuid().ToString("N");
        var teacherRole = await db.Users.Where(u => u.Role.Name == "Teacher").Select(u => u.RoleId).FirstAsync();
        var studentRole = await db.Users.Where(u => u.Role.Name == "Student").Select(u => u.RoleId).FirstAsync();
        var teacher = User.Create(null, "synthetic-hash", "Portal", "teacher", teacherRole, phone: "+12025550123", username: marker+"-teacher", isForeignNational: true);
        var otherTeacher = User.Create(null, "synthetic-hash", "Other", "teacher", teacherRole, phone: "+12025550123", username: marker+"-other-teacher", isForeignNational: true);
        var student = User.Create(null, "synthetic-hash", "Portal", "student", studentRole, phone: "+12025550123", username: marker+"-student", isForeignNational: true);
        var otherStudent = User.Create(null, "synthetic-hash", "Other", "student", studentRole, phone: "+12025550123", username: marker+"-other-student", isForeignNational: true);
        var unmarkedStudent = User.Create(null, "synthetic-hash", "Unmarked", "student", studentRole, phone: "+12025550123", username: marker+"-unmarked", isForeignNational: true);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var term = AcademicTerm.Create(marker, marker[..20], today, today.AddDays(40));
        db.Users.AddRange(teacher, otherTeacher, student, otherStudent, unmarkedStudent);
        db.AcademicTerms.Add(term);
        await db.SaveChangesAsync();
        var catalogCourse = Course.Create(Guid.NewGuid().ToString(), Guid.NewGuid().ToString());
        db.Courses.Add(catalogCourse);
        await db.SaveChangesAsync();
        var own = Class.Create(catalogCourse.Id, marker+" own", "A1", term.Id, 12, 90, teacher.Id, 8);
        var foreign = Class.Create(catalogCourse.Id, marker+" foreign", "A1", term.Id, 12, 90, otherTeacher.Id, 8);
        db.Classes.AddRange(own, foreign);
        await db.SaveChangesAsync();
        var ownEnrollment = ClassEnrollment.Create(own.Id, student.Id);
        var unmarkedEnrollment = ClassEnrollment.Create(own.Id, unmarkedStudent.Id);
        var foreignEnrollment = ClassEnrollment.Create(foreign.Id, otherStudent.Id);
        var occurrence = ClassSessionOccurrence.Create(own.Id, now.AddHours(1), now.AddHours(2), 1);
        var foreignOccurrence = ClassSessionOccurrence.Create(foreign.Id, now.AddHours(1), now.AddHours(2), 1);
        var assignment = ClassAssignment.Create(own.Id, "Own assignment", now.AddDays(1), 10, SubmissionType.Text, teacher.Id);
        var foreignAssignment = ClassAssignment.Create(foreign.Id, "Foreign assignment", now.AddDays(1), 10, SubmissionType.Text, otherTeacher.Id);
        var live = LiveSession.Create(own.Id, teacher.Id);
        var foreignLive = LiveSession.Create(foreign.Id, otherTeacher.Id);
        db.ClassEnrollments.AddRange(ownEnrollment, unmarkedEnrollment, foreignEnrollment);
        db.ClassSessionOccurrences.AddRange(occurrence, foreignOccurrence);
        db.ClassAssignments.AddRange(assignment, foreignAssignment);
        db.LiveSessions.AddRange(live, foreignLive);
        await db.SaveChangesAsync();
        db.AttendanceRecords.AddRange(AttendanceRecord.MarkManual(occurrence.Id, student.Id, AttendanceStatus.Present, teacher.Id, "private note"),
            AttendanceRecord.MarkManual(foreignOccurrence.Id, otherStudent.Id, AttendanceStatus.Absent, otherTeacher.Id));
        var submission = AssignmentSubmission.CreateDraft(assignment.Id, student.Id, "private answer");
        submission.Submit(SubmissionType.Text, now.AddDays(1), false);
        submission.Grade(8, 10, "private feedback", teacher.Id);
        var draft = AssignmentSubmission.CreateDraft(assignment.Id, unmarkedStudent.Id, "draft content");
        db.AssignmentSubmissions.AddRange(submission, draft);
        await db.SaveChangesAsync();

        Assert.Equal("Portal teacher", (await sender.Send(new GetAgentTeacherProfile(teacher.Id))).Data!.FullName);
        Assert.False((await sender.Send(new GetAgentTeacherProfile(student.Id))).Ok);
        Assert.Equal(own.Id, Assert.Single((await sender.Send(new ListAgentTeachingClasses(teacher.Id, 0, 20))).Data!.Records).Id);
        Assert.Empty((await sender.Send(new ListAgentTeachingClasses(student.Id, 0, 20))).Data!.Records);
        Assert.Equal("invalid", (await sender.Send(new ListAgentTeachingClasses(teacher.Id, 0, 21))).Error);
        var roster = (await sender.Send(new ListAgentTeachingRoster(teacher.Id, own.Id, 0, 1))).Data!;
        Assert.Single(roster.Records);
        Assert.NotNull(roster.NextAfterId);
        var next = (await sender.Send(new ListAgentTeachingRoster(teacher.Id, own.Id, roster.NextAfterId!.Value, 1))).Data!;
        Assert.Single(next.Records);
        Assert.NotEqual(roster.Records[0].Id, next.Records[0].Id);
        Assert.Null(next.NextAfterId);
        Assert.Equal("not_found", (await sender.Send(new ListAgentTeachingRoster(teacher.Id, foreign.Id, 0, 20))).Error);
        Assert.Equal(occurrence.Id, Assert.Single((await sender.Send(new ListAgentTeachingSchedule(teacher.Id, own.Id, 0, 20))).Data!.Records).Id);
        Assert.Equal("not_found", (await sender.Send(new ListAgentTeachingSchedule(teacher.Id, foreign.Id, 0, 20))).Error);
        Assert.Equal(live.Id, Assert.Single((await sender.Send(new ListAgentTeachingLiveSessions(teacher.Id, own.Id, 0, 20))).Data!.Records).Id);
        Assert.Equal("not_found", (await sender.Send(new ListAgentTeachingLiveSessions(teacher.Id, foreign.Id, 0, 20))).Error);
        var attendance = (await sender.Send(new ListAgentTeachingAttendance(teacher.Id, occurrence.Id, 0, 20))).Data!.Records;
        Assert.Equal("Present", attendance.Single(a => a.StudentReference == student.Id).Status);
        Assert.Null(attendance.Single(a => a.StudentReference == unmarkedStudent.Id).Status);
        Assert.DoesNotContain("private note", System.Text.Json.JsonSerializer.Serialize(attendance));
        Assert.Equal("not_found", (await sender.Send(new ListAgentTeachingAttendance(teacher.Id, foreignOccurrence.Id, 0, 20))).Error);
        Assert.Equal(assignment.Id, Assert.Single((await sender.Send(new ListAgentTeachingAssignments(teacher.Id, own.Id, 0, 20))).Data!.Records).Id);
        Assert.Equal("not_found", (await sender.Send(new ListAgentTeachingAssignments(teacher.Id, foreign.Id, 0, 20))).Error);
        var submitted = Assert.Single((await sender.Send(new ListAgentTeachingSubmissions(teacher.Id, assignment.Id, 0, 20))).Data!.Records);
        Assert.Equal(submission.Id, submitted.Id);
        Assert.Equal(8, submitted.Score);
        Assert.DoesNotContain("private answer", System.Text.Json.JsonSerializer.Serialize(submitted));
        Assert.Equal("not_found", (await sender.Send(new ListAgentTeachingSubmissions(teacher.Id, foreignAssignment.Id, 0, 20))).Error);
        var canonical = await sender.Send(new GetClassGradebookQuery(own.Id, teacher.Id));
        var grades = (await sender.Send(new ListAgentTeachingGradebook(teacher.Id, own.Id, 0, 20))).Data!.Records;
        Assert.Equal(canonical.Data!.Rows.Count, grades.Count);
        Assert.Equal(canonical.Data.Rows.Single(x => x.StudentUserId == student.Id).FinalPercent,
            grades.Single(x => x.Id == student.Id).FinalPercent);
        Assert.Equal("not_found", (await sender.Send(new ListAgentTeachingGradebook(teacher.Id, foreign.Id, 0, 20))).Error);
        Assert.False(db.ChangeTracker.HasChanges());

        var denied = await TeacherPortalTools.ListRoster(sender, new HttpContextAccessor(), own.Id);
        Assert.Equal("forbidden", denied.Error);
        Assert.False(AgentScopes.IsRoleEligible("Student", AgentScopes.TeacherGradebookRead));
        Assert.False(AgentScopes.IsRoleEligible("Developer", AgentScopes.TeacherGradebookRead));
        Assert.False(AgentScopes.IsWorkloadScope(AgentScopes.TeacherGradebookRead));
        Assert.False(AgentScopes.CanUseDelegatedScope("Teacher", [AgentScopes.TeacherClassesRead],
            [AgentScopes.TeacherClassesRead], AgentScopes.TeacherGradebookRead));
    }
}
