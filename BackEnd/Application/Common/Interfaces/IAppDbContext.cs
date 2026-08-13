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
    DbSet<LiveSession> LiveSessions { get; }
    DbSet<LiveSessionParticipant> LiveSessionParticipants { get; }
    DbSet<LibraryItem> LibraryItems { get; }
    DbSet<GrammarLesson> GrammarLessons { get; }
    DbSet<ChatMessage> ChatMessages { get; }
    DbSet<ClassMaterial> ClassMaterials { get; }
    DbSet<AcademicTerm> AcademicTerms { get; }
    DbSet<AcademicProgram> AcademicPrograms { get; }
    DbSet<Course> Courses { get; }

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
}
