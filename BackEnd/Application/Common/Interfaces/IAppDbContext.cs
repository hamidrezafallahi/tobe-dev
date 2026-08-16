using System.Security.Claims;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<Role> Roles { get; }
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<CourseClass> CourseClasses { get; }
    DbSet<ClassEnrollment> ClassEnrollments { get; }
    DbSet<EnrollmentStatusChange> EnrollmentStatusChanges { get; }
    DbSet<ClassSchedule> ClassSchedules { get; }
    DbSet<ClassSessionOccurrence> ClassSessionOccurrences { get; }
    DbSet<AttendanceRecord> AttendanceRecords { get; }
    DbSet<LiveSession> LiveSessions { get; }
    DbSet<LiveSessionParticipant> LiveSessionParticipants { get; }
    DbSet<LibraryItem> LibraryItems { get; }
    DbSet<GrammarLesson> GrammarLessons { get; }
    DbSet<ChatMessage> ChatMessages { get; }
    DbSet<ClassMaterial> ClassMaterials { get; }
    DbSet<ClassModule> ClassModules { get; }
    DbSet<ClassModuleItem> ClassModuleItems { get; }
    DbSet<ClassAssignment> ClassAssignments { get; }
    DbSet<AssignmentSubmission> AssignmentSubmissions { get; }
    DbSet<ClassQuiz> ClassQuizzes { get; }
    DbSet<QuizQuestion> QuizQuestions { get; }
    DbSet<QuizChoice> QuizChoices { get; }
    DbSet<QuizAttempt> QuizAttempts { get; }
    DbSet<QuizAttemptAnswer> QuizAttemptAnswers { get; }
    DbSet<QuestionBankItem> QuestionBankItems { get; }
    DbSet<QuestionBankChoice> QuestionBankChoices { get; }
    DbSet<AcademicTerm> AcademicTerms { get; }
    DbSet<AcademicProgram> AcademicPrograms { get; }
    DbSet<Course> Courses { get; }
    DbSet<PlacementTest> PlacementTests { get; }
    DbSet<PlacementQuestion> PlacementQuestions { get; }
    DbSet<PlacementChoice> PlacementChoices { get; }
    DbSet<PlacementAttempt> PlacementAttempts { get; }
    DbSet<PlacementAttemptAnswer> PlacementAttemptAnswers { get; }
    DbSet<ClassAnnouncement> ClassAnnouncements { get; }
    DbSet<InAppNotification> InAppNotifications { get; }
    DbSet<EmailNotificationLog> EmailNotificationLogs { get; }
    DbSet<WaitlistEntry> WaitlistEntries { get; }
    DbSet<GradebookWeightPolicy> GradebookWeightPolicies { get; }
    DbSet<FeePlan> FeePlans { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<InvoiceLineItem> InvoiceLineItems { get; }
    DbSet<PaymentRecord> PaymentRecords { get; }
    DbSet<InvoiceDiscountChange> InvoiceDiscountChanges { get; }
    DbSet<CreditNote> CreditNotes { get; }
    DbSet<InvoiceVoidChange> InvoiceVoidChanges { get; }
    DbSet<OnlinePaymentIntent> OnlinePaymentIntents { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<Certificate> Certificates { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IJwtService
{
    string GenerateAccessToken(IEnumerable<Claim> claims);
    string GenerateRefreshToken();
}

public interface IPasswordHasherService
{
    string HashPassword(User user, string password);
    bool VerifyPassword(User user, string hashedPassword, string providedPassword);
}

public static class RoleNames
{
    public const string Developer = "Developer";
    public const string Director = "Director";
    public const string Staff = "Staff";
    public const string Teacher = "Teacher";
    public const string Student = "Student";

    public static readonly string[] All =
    [
        Developer, Director, Staff, Teacher, Student
    ];

    public static readonly string[] AdminRoles =
    [
        Developer, Director, Staff
    ];

    /// <summary>
    /// Extra JWT role claims for Developer so [Authorize(Roles=…)] educational endpoints succeed.
    /// Primary role claim remains Developer (first).
    /// </summary>
    public static readonly string[] DeveloperElevatedRoles =
    [
        Director, Staff, Teacher
    ];

    public static bool IsDeveloper(string? role) =>
        role is not null && role.Equals(Developer, StringComparison.OrdinalIgnoreCase);

    public static bool HasStaffAccess(string? role) =>
        role is not null && (
            role.Equals(Director, StringComparison.OrdinalIgnoreCase)
            || role.Equals(Staff, StringComparison.OrdinalIgnoreCase)
            || role.Equals(Developer, StringComparison.OrdinalIgnoreCase));

    public static bool HasDirectorAccess(string? role) =>
        role is not null && (
            role.Equals(Director, StringComparison.OrdinalIgnoreCase)
            || role.Equals(Developer, StringComparison.OrdinalIgnoreCase));

    public static bool CanOpenLiveSession(string? role) =>
        role is not null && (
            role.Equals(Teacher, StringComparison.OrdinalIgnoreCase)
            || role.Equals(Director, StringComparison.OrdinalIgnoreCase)
            || role.Equals(Developer, StringComparison.OrdinalIgnoreCase));
}
