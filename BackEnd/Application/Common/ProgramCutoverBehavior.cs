using Common;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Application.Features.Catalog;
using LanguageInstitute.Application.Features.Classes;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Application.Features.Grammar;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Application.Features.PublicSite;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;
using MediatR;
using LanguageInstitute.Domain.Interfaces;

namespace LanguageInstitute.Application.Common;

/// <summary>One application boundary for retired write contracts, including non-HTTP MediatR callers.
/// No read, historical row, or existing class/enrollment operation is disabled by this boundary.</summary>
public sealed class ProgramCutoverBehavior<TRequest, TResponse>(IUnitOfWork db)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    internal static string? BlockReason(object request) => request switch
    {
        CreateClassCommand c when c.ProgramId is not > 0 ||
            c.PlannedSessionCount is not > 0 || c.SessionDurationMinutes is not (>= 15 and <= 240)
            => "New classes require an active program and an explicit session plan.",
        CreateClassFromCourseCommand or CreateCourseCommand or UpdateCourseCommand or DeleteCourseCommand
            or UpsertCoursePublicProfileCommand
            => "Legacy course writes are retired. Use the program and class catalog.",
        UpsertFeePlanCommand c when c.CourseId.HasValue
            => "Course fee writes are retired. Use program or class fee plans.",
        UpsertGradebookWeightsCommand c when c.CourseId.HasValue
            => "Course grade weights are retired. Use class grade weights.",
        CreateGrammarLessonCommand c when c.RelatedCourseId.HasValue
            => "Course grammar links are retired. Use relatedProgramId.",
        UpdateGrammarLessonCommand c when c.RelatedCourseId.HasValue
            => "Course grammar links are retired. Use relatedProgramId.",
        SendNotificationBroadcastCommand c when Enum.TryParse<BroadcastAudience>(c.Audience, true, out var a)
            && a == BroadcastAudience.Course
            => "Course broadcasts are retired. Select a program or class explicitly.",
        _ => null
    };

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        // The real API has one final model. Legacy migration fixtures may still
        // exercise the pre-cutover model, but there is no runtime feature switch.
        var reason = BlockReason(request);
        if (reason is null || db.CourseClasses.HasLegacyCourseLink)
            return await next(cancellationToken);
        if (!typeof(ServiceResponse).IsAssignableFrom(typeof(TResponse)))
            throw new DomainException(reason);
        var response = (ServiceResponse)(object)Activator.CreateInstance<TResponse>()!;
        response.IsSuccess = false;
        response.StatusCode = 409;
        response.Error = reason;
        return (TResponse)(object)response;
    }
}
