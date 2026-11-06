using System.Text.Json;
using Common;
using FluentValidation;
using FluentValidation.Results;
using LanguageInstitute.Domain.Common;
using MediatR;

namespace LanguageInstitute.Application.Common;

/// <summary>
/// Runs a command's validators before its handler. An invalid command becomes a failed ServiceResult naming each
/// field and rule, which the frontend turns into a sentence, so a validator never needs a translated message.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();
        foreach (var validator in validators)
            failures.AddRange((await validator.ValidateAsync(request, cancellationToken)).Errors);
        if (failures.Count == 0)
            return await next(cancellationToken);

        if (!typeof(ServiceResponse).IsAssignableFrom(typeof(TResponse)))
            throw new DomainException(failures[0].ErrorMessage);

        var response = (ServiceResponse)(object)Activator.CreateInstance<TResponse>()!;
        response.IsSuccess = false;
        response.StatusCode = 400;
        response.Error = failures[0].ErrorMessage;
        response.Code = ErrorCodes.ValidationFailed;
        response.FieldErrors = failures.Select(ToFieldError).DistinctBy(f => f.Field).ToList();
        return (TResponse)(object)response;
    }

    private static FieldError ToFieldError(ValidationFailure failure) => new(
        JsonNamingPolicy.CamelCase.ConvertName(failure.PropertyName.Split('.')[^1].Split('[')[0]),
        RuleOf(failure.ErrorCode),
        ArgsOf(failure));

    private static string RuleOf(string? validator) => validator switch
    {
        "NotNullValidator" or "NotEmptyValidator" => ErrorCodes.Rules.Required,
        "MaximumLengthValidator" => ErrorCodes.Rules.TooLong,
        "MinimumLengthValidator" => ErrorCodes.Rules.TooShort,
        "GreaterThanValidator" or "GreaterThanOrEqualValidator" or "LessThanValidator" or "LessThanOrEqualValidator"
            or "InclusiveBetweenValidator" or "ExclusiveBetweenValidator" => ErrorCodes.Rules.OutOfRange,
        _ => ErrorCodes.Rules.Invalid
    };

    /// <summary>The limits a sentence can quote; FluentValidation names them in its message placeholders.</summary>
    private static Dictionary<string, object>? ArgsOf(ValidationFailure failure)
    {
        var args = new Dictionary<string, object>();
        foreach (var (name, value) in failure.FormattedMessagePlaceholderValues ?? [])
        {
            if (name is "MaxLength" or "MinLength" or "From" or "To" or "ComparisonValue" && value is int or long)
                args[JsonNamingPolicy.CamelCase.ConvertName(name)] = value;
        }
        return args.Count == 0 ? null : args;
    }
}
