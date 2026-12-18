using Api.AgentInterface;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class StudentPortalReadTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    public StudentPortalReadTests(InstituteApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Portal_reads_only_owned_or_enrolled_data_and_does_not_change_records()
    {
        using var rest = _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var marker = "portal-" + Guid.NewGuid().ToString("N");
        var role = await db.Users.Where(u => u.Role.Name == "Student").Select(u => u.RoleId).FirstAsync();
        var teacher = await db.Users.Where(u => u.Role.Name == "Teacher").Select(u => u.Id).FirstAsync();
        var owner = User.Create(null, "synthetic-hash", "Portal", "owner", role, phone: "+12025550123", username: marker+"-own", isForeignNational: true);
        var other = User.Create(null, "synthetic-hash", "Portal", "other", role, phone: "+12025550123", username: marker+"-other", isForeignNational: true);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var now = DateTime.UtcNow;
        var term = AcademicTerm.Create(marker, marker[..20], today, today.AddDays(40));
        db.Users.AddRange(owner, other);
        db.AcademicTerms.Add(term);
        await db.SaveChangesAsync();
        var catalogCourse = Course.Create(Guid.NewGuid().ToString(), Guid.NewGuid().ToString());
        db.Courses.Add(catalogCourse);
        await db.SaveChangesAsync();
        var ownClass = Class.Create(catalogCourse.Id, marker+" own", "A1", term.Id, 12, 90, teacher, 8);
        var foreignClass = Class.Create(catalogCourse.Id, marker+" foreign", "A1", term.Id, 12, 90, teacher, 8);
        db.Classes.AddRange(ownClass, foreignClass);
        await db.SaveChangesAsync();
        var enrollment = ClassEnrollment.Create(ownClass.Id, owner.Id);
        var foreignEnrollment = ClassEnrollment.Create(foreignClass.Id, other.Id);
        var ownSession = ClassSessionOccurrence.Create(ownClass.Id, now.AddHours(1), now.AddHours(2), 1);
        var foreignSession = ClassSessionOccurrence.Create(foreignClass.Id, now.AddHours(1), now.AddHours(2), 1);
        var assignment = ClassAssignment.Create(ownClass.Id, "Own homework", now.AddDays(1), 10, SubmissionType.Text, teacher);
        var foreignAssignment = ClassAssignment.Create(foreignClass.Id, "Foreign homework", now.AddDays(1), 10, SubmissionType.Text, teacher);
        var library = LibraryItem.Create("Own resource", MediaType.Pdf, "/private/own.pdf", "application/pdf", teacher);
        var foreignLibrary = LibraryItem.Create("Foreign resource", MediaType.Pdf, "/private/foreign.pdf", "application/pdf", teacher);
        db.ClassEnrollments.AddRange(enrollment, foreignEnrollment);
        db.ClassSessionOccurrences.AddRange(ownSession, foreignSession);
        db.ClassAssignments.AddRange(assignment, foreignAssignment);
        db.LibraryItems.AddRange(library, foreignLibrary);
        await db.SaveChangesAsync();
        db.ClassMaterials.AddRange(ClassMaterial.Create(ownClass.Id, library.Id), ClassMaterial.Create(foreignClass.Id, foreignLibrary.Id));
        db.AttendanceRecords.AddRange(AttendanceRecord.MarkManual(ownSession.Id, owner.Id, AttendanceStatus.Present, teacher, "private staff note"),
            AttendanceRecord.MarkManual(foreignSession.Id, other.Id, AttendanceStatus.Absent, teacher));
        var ownSubmission = AssignmentSubmission.CreateDraft(assignment.Id, owner.Id, "private answer");
        ownSubmission.Submit(SubmissionType.Text, now.AddDays(1), false);
        ownSubmission.Grade(8, 10, "Own feedback", teacher);
        db.AssignmentSubmissions.Add(ownSubmission);
        var ownLive = LiveSession.Create(ownClass.Id, teacher);
        var foreignLive = LiveSession.Create(foreignClass.Id, teacher);
        db.LiveSessions.AddRange(ownLive, foreignLive);
        var notification = InAppNotification.CreateInApp(owner.Id, "portal.fixture", "Own notification", "Own body", "class", ownClass.Id);
        var foreignNotification = InAppNotification.CreateInApp(other.Id, "portal.fixture", "Foreign notification", "Foreign body", "class", foreignClass.Id);
        db.InAppNotifications.AddRange(notification, foreignNotification);
        var invoice = Invoice.IssueFromEnrollment(enrollment.Id, owner.Id, FeePlan.DefaultCurrency, today.AddDays(-4), today.AddDays(-1), [new("Tuition",100m)]);
        var foreignInvoice = Invoice.IssueFromEnrollment(foreignEnrollment.Id, other.Id, FeePlan.DefaultCurrency, today, today.AddDays(2), [new("Tuition",200m)]);
        db.Invoices.AddRange(invoice, foreignInvoice);
        await db.SaveChangesAsync();

        Assert.Equal("Portal owner", (await sender.Send(new GetAgentStudentProfile(owner.Id))).Data!.FullName);
        var sessions = await sender.Send(new ListAgentStudentSchedule(owner.Id, 0, 20));
        Assert.Equal(ownSession.Id, Assert.Single(sessions.Data!.Records).Id);
        Assert.Equal("invalid", (await sender.Send(new ListAgentStudentSchedule(owner.Id, 0, 21))).Error);
        Assert.Empty((await sender.Send(new ListAgentStudentSchedule(owner.Id, ownSession.Id, 1))).Data!.Records);
        var homework = Assert.Single((await sender.Send(new ListAgentStudentAssignments(owner.Id, 0, 20))).Data!.Records);
        Assert.Equal(assignment.Id, homework.Id);
        Assert.Equal(8, homework.Score);
        Assert.Equal("Own feedback", homework.Feedback);
        Assert.DoesNotContain("private answer", System.Text.Json.JsonSerializer.Serialize(homework));
        Assert.Equal(ownSession.Id, Assert.Single((await sender.Send(new ListAgentStudentAttendance(owner.Id, 0, 20))).Data!.Records).OccurrenceId);
        Assert.Equal(ownClass.Id, (await sender.Send(new GetAgentStudentProgress(owner.Id, ownClass.Id))).Data!.ClassId);
        Assert.Equal("not_found", (await sender.Send(new GetAgentStudentProgress(owner.Id, foreignClass.Id))).Error);
        var bill = Assert.Single((await sender.Send(new ListAgentStudentInvoices(owner.Id, 0, 20))).Data!.Records);
        Assert.Equal(invoice.Id, bill.Id);
        Assert.Equal(100m, bill.RemainingAmount);
        Assert.Equal("Issued", bill.StoredStatus);
        Assert.Equal(InvoiceStatus.Issued, (await db.Invoices.AsNoTracking().SingleAsync(i=>i.Id==invoice.Id)).Status);
        var material = Assert.Single((await sender.Send(new ListAgentStudentLibrary(owner.Id, 0, 20))).Data!.Records);
        Assert.Equal(library.Id, material.Id);
        Assert.DoesNotContain("/private/", System.Text.Json.JsonSerializer.Serialize(material));
        Assert.Equal(ownLive.Id, Assert.Single((await sender.Send(new ListAgentStudentLiveSessions(owner.Id, 0, 20))).Data!.Records).Id);
        var notice = Assert.Single((await sender.Send(new ListAgentStudentNotifications(owner.Id, 0, 20))).Data!.Records);
        Assert.Equal(notification.Id, notice.Id);
        Assert.False(notice.IsRead);
        Assert.Null((await db.InAppNotifications.AsNoTracking().SingleAsync(n=>n.Id==notification.Id)).ReadAt);
        Assert.False(db.ChangeTracker.HasChanges());

        var denied = await StudentPortalTools.ListInvoices(sender, new HttpContextAccessor());
        Assert.Equal("forbidden", denied.Error);
        Assert.False(AgentScopes.IsRoleEligible("Teacher", AgentScopes.StudentNotificationsRead));
        Assert.False(AgentScopes.IsWorkloadScope(AgentScopes.StudentNotificationsRead));
    }
}
