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
    public const string VocabularyDraftWrite = "vocabulary.draft.write";
    public const string GrammarDraftWrite = "grammar.draft.write";
    public static readonly string[] WorkloadScopes = [ArticlesRead, ArticlesDraftWrite, ArticlesPublish, VocabularyDraftWrite, GrammarDraftWrite];
    public const string ProfileRead = "user.profile.read";
    public const string StudentClassesRead = "student.classes.read";
    public const string StudentPlacementRead = "student.placement.read";
    public const string StudentAssignmentsRead = "student.assignments.read";
    public const string StudentProgressRead = "student.progress.read";
    public const string StudentInvoicesRead = "student.invoices.read";
    public const string StudentNotificationsRead = "student.notifications.read";
    public const string TeacherClassesRead = "teacher.classes.read";
    public const string TeacherAttendanceRead = "teacher.attendance.read";
    public const string TeacherAssignmentsRead = "teacher.assignments.read";
    public const string TeacherGradebookRead = "teacher.gradebook.read";

    public static bool IsWorkloadScope(string scope) => scope is ArticlesRead or ArticlesDraftWrite or ArticlesPublish or VocabularyDraftWrite or GrammarDraftWrite;
    public static bool IsDelegatedScope(string scope) => scope is ProfileRead or StudentClassesRead or StudentPlacementRead or
        StudentAssignmentsRead or StudentProgressRead or StudentInvoicesRead or StudentNotificationsRead or TeacherClassesRead or TeacherAttendanceRead or
        TeacherAssignmentsRead or TeacherGradebookRead;

    // Primary role only; do not inherit Developer's synthetic REST elevated role claims here.
    // A positive result is necessary but never sufficient: OAuth grant, tool opt-in and object access are separate.
    public static bool IsRoleEligible(string role, string scope) => role switch
    {
        "Student" => scope is ProfileRead or StudentClassesRead or StudentPlacementRead or StudentAssignmentsRead or StudentProgressRead or StudentInvoicesRead or StudentNotificationsRead,
        "Teacher" => scope is ProfileRead or TeacherClassesRead or TeacherAttendanceRead or TeacherAssignmentsRead or TeacherGradebookRead,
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

// The session ID is taken only from a validated human JWT / persisted OAuth grant.
// A refresh, logout, role change, disablement or forced password reset invalidates delegation.
public sealed record ResolveAgentSession(int UserId, int SessionId) : IRequest<AgentUserIdentity?>;

public sealed class ResolveAgentSessionHandler(IUnitOfWork db) : IRequestHandler<ResolveAgentSession, AgentUserIdentity?>
{
    public async Task<AgentUserIdentity?> Handle(ResolveAgentSession request, CancellationToken ct)
    {
        if (request.UserId <= 0 || request.SessionId <= 0) return null;
        var now = DateTime.UtcNow;
        return await db.RefreshTokens.AsNoTracking()
            .Where(t => t.Id == request.SessionId && t.UserId == request.UserId &&
                !t.IsDeleted && !t.IsRevoked && t.ExpiryDate > now &&
                t.User.IsActive && !t.User.IsDeleted && !t.User.MustChangePassword &&
                t.User.Role.IsActive && !t.User.Role.IsDeleted &&
                (t.User.Role.Name == "Student" || t.User.Role.Name == "Teacher" ||
                 t.User.Role.Name == "Director" || t.User.Role.Name == "Staff" || t.User.Role.Name == "Developer"))
            .Select(t => new AgentUserIdentity(t.UserId, t.User.Role.Name))
            .SingleOrDefaultAsync(ct);
    }
}
