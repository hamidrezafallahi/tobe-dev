using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Capabilities.AgentIdentity;

// Reserved scope vocabulary, NOT a grant or tool inventory. No write permission is granted by this class.
// Frozen Studio article scopes are intentionally identical to Luca.
public static class AgentScopes
{
    public const string ArticlesRead = "articles.read";
    public const string ArticlesDraftWrite = "articles.draft.write";
    public const string ArticlesPublish = "articles.publish";
    public const string ProfileRead = "user.profile.read";
    public const string StudentClassesRead = "student.classes.read";
    public const string StudentPlacementRead = "student.placement.read";
    public const string StudentAssignmentsRead = "student.assignments.read";
    public const string StudentProgressRead = "student.progress.read";
    public const string StudentInvoicesRead = "student.invoices.read";
    public const string TeacherClassesRead = "teacher.classes.read";
    public const string TeacherAttendanceRead = "teacher.attendance.read";
    public const string TeacherAssignmentsRead = "teacher.assignments.read";

    public static bool IsWorkloadScope(string scope) => scope is ArticlesRead or ArticlesDraftWrite or ArticlesPublish;
    public static bool IsDelegatedScope(string scope) => scope is ProfileRead or StudentClassesRead or StudentPlacementRead or
        StudentAssignmentsRead or StudentProgressRead or StudentInvoicesRead or TeacherClassesRead or TeacherAttendanceRead or
        TeacherAssignmentsRead;

    // Primary role only; do not inherit Developer's synthetic REST elevated role claims here.
    // A positive result is necessary but never sufficient: OAuth grant, tool opt-in and object access are separate.
    public static bool IsRoleEligible(string role, string scope) => role switch
    {
        "Student" => scope is ProfileRead or StudentClassesRead or StudentPlacementRead or StudentAssignmentsRead or StudentProgressRead or StudentInvoicesRead,
        "Teacher" => scope is ProfileRead or TeacherClassesRead or TeacherAttendanceRead or TeacherAssignmentsRead,
        "Director" or "Staff" or "Developer" => scope == ProfileRead,
        _ => false
    };

    public static bool CanUseDelegatedScope(string currentPrimaryRole, IEnumerable<string> tokenScopes,
        IEnumerable<string> currentGrantedScopes, string requiredScope) =>
        IsDelegatedScope(requiredScope) && IsRoleEligible(currentPrimaryRole, requiredScope) &&
        tokenScopes.Contains(requiredScope, StringComparer.Ordinal) &&
        currentGrantedScopes.Contains(requiredScope, StringComparer.Ordinal);
}

// Internal application request for a future authenticated delegated subject. Never bind this request to MCP arguments.
// No email, national code, login name, or token in the response. Does not authenticate, check grant or establish ownership.
public sealed record ResolveAgentUser(int UserId) : IRequest<AgentUserIdentity?>;
public sealed record AgentUserIdentity(int UserId, string PrimaryRole);

public sealed class ResolveAgentUserHandler(IUnitOfWork db) : IRequestHandler<ResolveAgentUser, AgentUserIdentity?>
{
    public async Task<AgentUserIdentity?> Handle(ResolveAgentUser request, CancellationToken ct)
    {
        if (request.UserId <= 0) return null;
        return await db.Users.AsNoTracking()
            .Where(u => u.Id == request.UserId && u.IsActive && !u.IsDeleted && !u.MustChangePassword &&
                u.Role.IsActive && !u.Role.IsDeleted &&
                (u.Role.Name == "Student" || u.Role.Name == "Teacher" || u.Role.Name == "Director" ||
                 u.Role.Name == "Staff" || u.Role.Name == "Developer"))
            .Select(u => new AgentUserIdentity(u.Id, u.Role.Name))
            .SingleOrDefaultAsync(ct);
    }
}
