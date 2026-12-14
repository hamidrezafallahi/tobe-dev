using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Notifications;

internal sealed record BroadcastRecipients(bool TargetFound, List<int> UserIds, string? TargetName);

internal static class BroadcastAudienceResolver
{
    public const string InvalidAudience = "Audience is invalid.";

    public static bool TryParse(string? value, out BroadcastAudience audience) =>
        Enum.TryParse(value, ignoreCase: true, out audience)
        && !int.TryParse(value, out _)
        && Enum.IsDefined(audience);

    public static string NotFoundMessage(BroadcastAudience audience) => audience switch
    {
        BroadcastAudience.Course => "Course not found.",
        BroadcastAudience.Program => "Program not found.",
        _ => "Class not found."
    };

    public static async Task<BroadcastRecipients> ResolveAsync(
        IUnitOfWork db,
        BroadcastAudience audience,
        int? targetId,
        int senderUserId,
        CancellationToken cancellationToken)
    {
        switch (audience)
        {
            case BroadcastAudience.AllUsers:
                // RoleNames.All leaves out the Guest accounts of public class links.
                return new BroadcastRecipients(true, await db.Users
                    .Where(u => RoleNames.All.Contains(u.Role.Name) && u.Id != senderUserId)
                    .Select(u => u.Id)
                    .ToListAsync(cancellationToken), null);

            case BroadcastAudience.AllStudents:
                return new BroadcastRecipients(true, await db.Users
                    .Where(u => u.Role.Name == RoleNames.Student)
                    .Select(u => u.Id)
                    .ToListAsync(cancellationToken), null);

            case BroadcastAudience.AllStaff:
                return new BroadcastRecipients(true, await UsersInRoleAsync(db, RoleNames.Staff, senderUserId, cancellationToken), null);

            case BroadcastAudience.AllTeachers:
                return new BroadcastRecipients(true, await UsersInRoleAsync(db, RoleNames.Teacher, senderUserId, cancellationToken), null);

            case BroadcastAudience.Class:
            {
                var name = await db.CourseClasses.Where(c => c.Id == targetId)
                    .Select(c => c.Title).FirstOrDefaultAsync(cancellationToken);
                if (name is null)
                    return new BroadcastRecipients(false, [], null);
                return new BroadcastRecipients(true, await StudentsAsync(
                    NotificationFanOut.ReachableEnrollments(db).Where(e => e.ClassId == targetId),
                    cancellationToken), name);
            }

            case BroadcastAudience.Course:
            {
                if (!db.CourseClasses.HasLegacyCourseLink) return new(false, [], null);
                var name = await db.Courses.Where(c => c.Id == targetId)
                    .Select(c => c.Name).FirstOrDefaultAsync(cancellationToken);
                if (name is null)
                    return new BroadcastRecipients(false, [], null);
                return new BroadcastRecipients(true, await StudentsAsync(
                    NotificationFanOut.ReachableEnrollments(db).Where(e => e.Class.CourseId == targetId),
                    cancellationToken), name);
            }

            default:
            {
                var name = await db.AcademicPrograms.Where(p => p.Id == targetId)
                    .Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
                if (name is null)
                    return new BroadcastRecipients(false, [], null);
                var enrollments = NotificationFanOut.ReachableEnrollments(db);
                enrollments = db.CourseClasses.HasLegacyCourseLink
                    ? enrollments.Where(e => e.Class.ProgramId == targetId
                        || (e.Class.ProgramId == null && e.Class.Course != null && e.Class.Course.ProgramId == targetId))
                    : enrollments.Where(e => e.Class.ProgramId == targetId);
                return new BroadcastRecipients(true, await StudentsAsync(enrollments, cancellationToken), name);
            }
        }
    }

    private static Task<List<int>> UsersInRoleAsync(
        IUnitOfWork db,
        string role,
        int senderUserId,
        CancellationToken cancellationToken) =>
        db.Users.Where(u => u.Role.Name == role && u.Id != senderUserId).Select(u => u.Id).ToListAsync(cancellationToken);

    private static Task<List<int>> StudentsAsync(
        IQueryable<LanguageInstitute.Domain.Entities.ClassEnrollment> enrollments,
        CancellationToken cancellationToken) =>
        enrollments.Select(e => e.StudentUserId).Distinct().ToListAsync(cancellationToken);
}
