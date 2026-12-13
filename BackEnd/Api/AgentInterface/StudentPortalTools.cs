using System.ComponentModel;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Application.Capabilities.PublicContent;
using LanguageInstitute.Application.Dtos;
using MediatR;
using ModelContextProtocol.Server;

namespace Api.AgentInterface;

[McpServerToolType]
public sealed class StudentPortalTools
{
    internal const string Feature = "AgentInterface:StudentPortalEnabled";

    [McpServerTool(Name = "get_my_profile", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read your own minimal profile. No email, phone, login identifier or credentials.")]
    public static async Task<DiscoveryResult<StudentProfileCard>> GetProfile(ISender sender, IHttpContextAccessor context,
        CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.ProfileRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new GetAgentStudentProfile(student.Value), cancellationToken);
    }

    [McpServerTool(Name = "list_my_schedule", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List scheduled session metadata in your enrolled classes. No room codes or meeting credentials. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<StudentScheduleCard>>> ListSchedule(ISender sender, IHttpContextAccessor context,
        int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.StudentClassesRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentStudentSchedule(student.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_assignments", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List your own assignments and submission status, score and feedback. No answers, submission bodies or file paths. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<StudentAssignmentCard>>> ListAssignments(ISender sender, IHttpContextAccessor context,
        int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.StudentAssignmentsRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentStudentAssignments(student.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_attendance", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List only your own attendance records. No staff notes or roster. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<StudentAttendanceCard>>> ListAttendance(ISender sender, IHttpContextAccessor context,
        int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.StudentProgressRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentStudentAttendance(student.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "get_my_progress", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read your own progress for one actively enrolled class using the existing gradebook calculation.")]
    public static async Task<DiscoveryResult<StudentProgressDto>> GetProgress(ISender sender, IHttpContextAccessor context,
        int classId, CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.StudentProgressRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new GetAgentStudentProgress(student.Value, classId), cancellationToken);
    }

    [McpServerTool(Name = "list_my_invoices", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read your own issued invoice summaries and stored payment status; no payment execution or gateway information. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<StudentInvoiceCard>>> ListInvoices(ISender sender, IHttpContextAccessor context,
        int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.StudentInvoicesRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentStudentInvoices(student.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_learning_resources", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read assigned library resource metadata. No file paths, tokens or download credentials. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<StudentLibraryCard>>> ListLibrary(ISender sender, IHttpContextAccessor context,
        int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.StudentClassesRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentStudentLibrary(student.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_live_sessions", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read metadata of open sessions in your active classes. No join tokens, room codes or participant roster. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<StudentLiveCard>>> ListLiveSessions(ISender sender, IHttpContextAccessor context,
        int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.StudentClassesRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentStudentLiveSessions(student.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_notifications", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read your existing notifications without sending messages or marking them read. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<StudentNotificationCard>>> ListNotifications(ISender sender, IHttpContextAccessor context,
        int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await PlacementEnrollmentTools.StudentAsync(context, AgentScopes.StudentNotificationsRead, Feature);
        if (student == null) return new(false, "forbidden", null);
        return await sender.Send(new ListAgentStudentNotifications(student.Value, afterId, limit), cancellationToken);
    }
}
