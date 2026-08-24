using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Terms;

public record CreateAcademicTermCommand(
    string Name,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    int? CurrentUserId) : IRequest<ServiceResult<AcademicTermDto>>;

public record UpdateAcademicTermCommand(
    int Id,
    string Name,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    int? CurrentUserId) : IRequest<ServiceResult<AcademicTermDto>>;

public record SetAcademicTermStatusCommand(int Id, bool Open, int? CurrentUserId)
    : IRequest<ServiceResult<AcademicTermDto>>;

