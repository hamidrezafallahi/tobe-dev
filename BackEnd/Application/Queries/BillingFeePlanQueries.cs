using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public record GetFeePlansQuery(int? CourseId, int? ClassId, int? TermId, int? ProgramId = null)
    : IRequest<ServiceResult<List<FeePlanDto>>>;

public record ResolveClassFeePlanQuery(int ClassId)
    : IRequest<ServiceResult<ResolvedFeePlanDto>>;

