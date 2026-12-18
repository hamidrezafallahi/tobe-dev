using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Billing;

public record UpsertFeePlanCommand(
    int? CourseId,
    int? ClassId,
    int? TermId,
    string Title,
    decimal Amount,
    string? Currency,
    int CurrentUserId)
    : IRequest<ServiceResult<FeePlanDto>>;
