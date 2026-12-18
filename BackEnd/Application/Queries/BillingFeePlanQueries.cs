using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Billing;

public record GetFeePlansQuery(int? CourseId, int? ClassId, int? TermId)
    : IRequest<ServiceResult<List<FeePlanDto>>>;

public record ResolveClassFeePlanQuery(int ClassId)
    : IRequest<ServiceResult<ResolvedFeePlanDto>>;
