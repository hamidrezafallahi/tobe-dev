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

public sealed class StudentAdmissionReadTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    public StudentAdmissionReadTests(InstituteApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Owner_projections_are_bounded_and_do_not_mutate_waitlist()
    {
        using var rest = _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var marker = "admission-" + Guid.NewGuid().ToString("N");
        var roleId = await db.Users.Where(u => u.Role.Name == "Student").Select(u => u.RoleId).FirstAsync();
        var teacherId = await db.Users.Where(u => u.Role.Name == "Teacher").Select(u => u.Id).FirstAsync();
        var owner = User.Create(null, "synthetic-hash", "Admission", "owner", roleId,
            phone: "+12025550123", username: marker + "-owner", isForeignNational: true);
        var other = User.Create(null, "synthetic-hash", "Admission", "other", roleId,
            phone: "+12025550123", username: marker + "-other", isForeignNational: true);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var term = AcademicTerm.Create(marker, marker[..20], today, today.AddDays(40));
        var test = PlacementTest.Create(marker, true);
        var draft = PlacementTest.Create(marker + "-draft", false);
        db.Users.AddRange(owner, other);
        db.AcademicTerms.Add(term);
        db.PlacementTests.AddRange(test, draft);
        await db.SaveChangesAsync();
        var catalogCourse = Course.Create(Guid.NewGuid().ToString(), Guid.NewGuid().ToString());
        db.Courses.Add(catalogCourse);
        await db.SaveChangesAsync();
        var course = Class.Create(catalogCourse.Id, marker, "A1", term.Id, 12, 90, teacherId, 8);
        db.Classes.Add(course);
        await db.SaveChangesAsync();
        var ownEnrollment = ClassEnrollment.Create(course.Id, owner.Id, initialStatus: EnrollmentStatus.PendingPayment, notes: "private-note");
        var foreignEnrollment = ClassEnrollment.Create(course.Id, other.Id);
        var ownWait = WaitlistEntry.Join(course.Id, owner.Id, 1);
        var foreignWait = WaitlistEntry.Join(course.Id, other.Id, 2);
        // Keep the offer valid; the snapshot must never trigger the REST expiry/notification process.
        ownWait.Offer(DateTime.UtcNow.AddHours(1));
        db.ClassEnrollments.AddRange(ownEnrollment, foreignEnrollment);
        db.WaitlistEntries.AddRange(ownWait, foreignWait);
        var ownAttempt = PlacementAttempt.Start(owner.Id, test.Id);
        ownAttempt.Complete(1, 2);
        var foreignAttempt = PlacementAttempt.Start(other.Id, test.Id);
        foreignAttempt.Complete(2, 2);
        db.PlacementAttempts.AddRange(ownAttempt, foreignAttempt);
        await db.SaveChangesAsync();

        var options = await sender.Send(new ListAgentPlacementOptions(test.Id - 1, 20));
        Assert.True(options.Ok);
        Assert.Contains(options.Data!.Records, x => x.Id == test.Id);
        Assert.DoesNotContain(options.Data.Records, x => x.Id == draft.Id);
        var attempts = await sender.Send(new ListOwnAgentPlacementAttempts(owner.Id, 0, 1));
        Assert.Equal(ownAttempt.Id, Assert.Single(attempts.Data!.Records).Id);
        Assert.Null(attempts.Data.NextAfterId);
        Assert.Empty((await sender.Send(new ListOwnAgentPlacementAttempts(owner.Id, ownAttempt.Id, 1))).Data!.Records);
        Assert.Equal("invalid", (await sender.Send(new ListOwnAgentPlacementAttempts(owner.Id, 0, 21))).Error);

        var enrollments = await sender.Send(new ListOwnAgentEnrollments(owner.Id, 0, 20));
        var row = Assert.Single(enrollments.Data!.Records);
        Assert.Equal(ownEnrollment.Id, row.Id);
        Assert.Equal("PendingPayment", row.Status);
        Assert.DoesNotContain("private-note", System.Text.Json.JsonSerializer.Serialize(row));
        var wait = await sender.Send(new ListOwnAgentWaitlist(owner.Id, 0, 20));
        var offer = Assert.Single(wait.Data!.Records);
        Assert.Equal(ownWait.Id, offer.Id);
        Assert.Equal("Offered", offer.StoredStatus);
        Assert.False(offer.OfferExpired);
        Assert.False(db.ChangeTracker.HasChanges());

        // Direct tool calls with no admitted request must fail closed, not query a caller-provided identity.
        var denied = await PlacementEnrollmentTools.ListMyEnrollments(sender, new HttpContextAccessor());
        Assert.False(denied.Ok);
        Assert.Equal("forbidden", denied.Error);
    }
}
