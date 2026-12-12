using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public record UpsertFeePlanCommand(
    int? CourseId,
    int? ClassId,
    int? TermId,
    string Title,
    decimal Amount,
    string? Currency,
    int CurrentUserId,
    int? ProgramId = null)
    : IRequest<ServiceResult<FeePlanDto>>;

