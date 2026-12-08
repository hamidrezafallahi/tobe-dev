using System.Security.Claims;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;

namespace LanguageInstitute.Application.Common.Interfaces;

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
    /// <summary>
    /// Visitor who entered a live class through its public link with only a display name. Kept out of
    /// <see cref="All"/> so no one can give this role to an account; the API lets it reach only the classroom.
    /// </summary>
    public const string Guest = "Guest";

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

    public static bool IsGuest(string? role) =>
        role is not null && role.Equals(Guest, StringComparison.OrdinalIgnoreCase);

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

    /// <summary>
    /// Whether <paramref name="callerRole"/> may give <paramref name="targetRole"/> to an account,
    /// or edit/delete an account that holds it. Director and Developer can manage Director, Staff,
    /// Teacher and Student accounts. Staff can manage Teacher and Student accounts.
    /// </summary>
    public static bool CanAssignRole(string? callerRole, string? targetRole)
    {
        if (string.Equals(targetRole, Staff, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(targetRole, Director, StringComparison.OrdinalIgnoreCase))
            return HasDirectorAccess(callerRole);

        return HasStaffAccess(callerRole) &&
            (string.Equals(targetRole, Teacher, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(targetRole, Student, StringComparison.OrdinalIgnoreCase));
    }

    public static bool CanOpenLiveSession(string? role) =>
        role is not null && (
            role.Equals(Teacher, StringComparison.OrdinalIgnoreCase)
            || role.Equals(Director, StringComparison.OrdinalIgnoreCase)
            || role.Equals(Developer, StringComparison.OrdinalIgnoreCase));
}
