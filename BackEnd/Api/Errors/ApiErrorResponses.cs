using System.Text.Json;
using Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Api;

/// <summary>Stamps the key and trace id on the failures controllers return.</summary>
internal sealed class ServiceFailureFilter(ILogger<ServiceFailureFilter> logger) : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ObjectResult { Value: ServiceResponse { IsSuccess: false } failure })
            return;

        ApiErrors.Stamp(failure, ApiErrors.TraceIdOf(context.HttpContext));
        if (ExceptionMapper.IsUnexpected(failure))
            logger.LogError("Request failed TraceId={TraceId} {Method} {Path} Status={Status} Error={Error}",
                failure.TraceId, context.HttpContext.Request.Method, context.HttpContext.Request.Path.Value, failure.StatusCode, failure.Error);
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}

/// <summary>Replaces MVC's ProblemDetails for bare results such as Unauthorized() and NotFound().</summary>
internal sealed class EnvelopeClientErrorFactory : IClientErrorFactory
{
    public IActionResult GetClientError(ActionContext actionContext, IClientErrorActionResult clientError)
    {
        var failure = ApiErrors.ForStatus(clientError.StatusCode ?? StatusCodes.Status500InternalServerError);
        ApiErrors.Stamp(failure, ApiErrors.TraceIdOf(actionContext.HttpContext));
        return new ObjectResult(failure) { StatusCode = failure.StatusCode };
    }
}

internal static class ApiErrorResponses
{
    /// <summary>Requests that fail model binding answer in the envelope, naming the fields that were wrong.</summary>
    public static IServiceCollection AddApiErrorResponses(this IServiceCollection services)
    {
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddProblemDetails();
        services.Replace(ServiceDescriptor.Singleton<IClientErrorFactory, EnvelopeClientErrorFactory>());
        services.Configure<MvcOptions>(o => o.Filters.Add<ServiceFailureFilter>());
        services.Configure<ApiBehaviorOptions>(o => o.InvalidModelStateResponseFactory = InvalidRequest);
        return services;
    }

    /// <summary>Gives a body to answers that have none: a refused token, a missing route, a wrong method.</summary>
    public static IApplicationBuilder UseEnvelopeForEmptyErrors(this IApplicationBuilder app) =>
        app.UseStatusCodePages(context => ApiErrors.WriteAsync(
            context.HttpContext,
            ApiErrors.ForStatus(context.HttpContext.Response.StatusCode),
            context.HttpContext.RequestAborted));

    private static IActionResult InvalidRequest(ActionContext context)
    {
        var bodyNames = context.ActionDescriptor.Parameters.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fields = context.ModelState
            .Where(entry => entry.Value is { ValidationState: ModelValidationState.Invalid })
            .Select(entry => ToFieldError(entry.Key, entry.Value!, bodyNames))
            .OfType<FieldError>()
            .DistinctBy(f => f.Field)
            .ToList();

        var failure = ServiceResponse.Failed("The request is not valid.");
        failure.Code = fields.Count > 0 ? ErrorCodes.ValidationFailed : ErrorCodes.InvalidRequest;
        failure.FieldErrors = fields.Count > 0 ? fields : null;
        ApiErrors.Stamp(failure, ApiErrors.TraceIdOf(context.HttpContext));
        return new ObjectResult(failure) { StatusCode = failure.StatusCode };
    }

    /// <summary>null when the entry is about the body as a whole (unreadable JSON, no body at all).</summary>
    private static FieldError? ToFieldError(string key, ModelStateEntry entry, HashSet<string> bodyNames)
    {
        var name = key.Split('.', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.TrimStart('$').Split('[')[0];
        if (string.IsNullOrEmpty(name) || bodyNames.Contains(key))
            return null;
        var required = entry.Errors.Any(e => e.ErrorMessage.Contains("is required", StringComparison.OrdinalIgnoreCase));
        return new FieldError(
            JsonNamingPolicy.CamelCase.ConvertName(name),
            required ? ErrorCodes.Rules.Required : ErrorCodes.Rules.Invalid);
    }
}
