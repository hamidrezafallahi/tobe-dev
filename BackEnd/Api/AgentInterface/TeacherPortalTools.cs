using System.ComponentModel;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Application.Capabilities.PublicContent;
using MediatR;
using ModelContextProtocol.Server;

namespace Api.AgentInterface;

[McpServerToolType]
public sealed class TeacherPortalTools
{
    internal const string Feature = "AgentInterface:TeacherPortalEnabled";

    [McpServerTool(Name = "get_my_profile", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read your own minimal teacher profile. No contacts or credentials.")]
    public static async Task<DiscoveryResult<TeacherProfileCard>> GetProfile(ISender sender, IHttpContextAccessor context,
        CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.ProfileRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new GetAgentTeacherProfile(teacher.Value), cancellationToken);
    }

    [McpServerTool(Name = "list_my_teaching_classes", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List classes currently assigned to you as teacher. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<TeacherClassCard>>> ListClasses(ISender sender, IHttpContextAccessor context,
        int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.TeacherClassesRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentTeachingClasses(teacher.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_class_roster", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List active students in one assigned class, with names and enrollment references only. No contacts or notes. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<TeacherRosterCard>>> ListRoster(ISender sender, IHttpContextAccessor context,
        int classId, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.TeacherClassesRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentTeachingRoster(teacher.Value, classId, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_teaching_schedule", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List scheduled session occurrences in one assigned class, including cancellation status. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<TeacherScheduleCard>>> ListSchedule(ISender sender, IHttpContextAccessor context,
        int classId, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.TeacherClassesRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentTeachingSchedule(teacher.Value, classId, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_teaching_live_sessions", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List session metadata in one assigned class for sessions you host. No room code, join credentials or participants. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<TeacherLiveCard>>> ListLiveSessions(ISender sender, IHttpContextAccessor context,
        int classId, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.TeacherClassesRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentTeachingLiveSessions(teacher.Value, classId, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_class_attendance", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read active roster and existing attendance marks for one occurrence in your assigned class. Null status means unmarked; no staff notes. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<TeacherAttendanceCard>>> ListAttendance(ISender sender, IHttpContextAccessor context,
        int occurrenceId, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.TeacherAttendanceRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentTeachingAttendance(teacher.Value, occurrenceId, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_class_assignments", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List assignments and grading metadata for one assigned class. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<TeacherAssignmentCard>>> ListAssignments(ISender sender, IHttpContextAccessor context,
        int classId, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.TeacherAssignmentsRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentTeachingAssignments(teacher.Value, classId, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_assignment_submissions", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List non-draft submission summaries and grades for one assignment in your assigned class. No answer text, file paths or URLs. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<TeacherSubmissionCard>>> ListSubmissions(ISender sender, IHttpContextAccessor context,
        int assignmentId, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.TeacherAssignmentsRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentTeachingSubmissions(teacher.Value, assignmentId, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_class_gradebook", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read computed gradebook rows for one assigned class. Cursor is student reference, not a caller identity. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<TeacherGradeCard>>> ListGradebook(ISender sender, IHttpContextAccessor context,
        int classId, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var teacher = await PlacementEnrollmentTools.ResolveActorAsync(context, AgentScopes.TeacherGradebookRead, Feature, "Teacher");
        if (teacher == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentTeachingGradebook(teacher.Value, classId, afterId, limit), cancellationToken);
    }
}
