using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Terms;

public record GetAcademicTermsQuery : IRequest<ServiceResult<List<AcademicTermDto>>>;

public record GetAcademicTermByIdQuery(int Id) : IRequest<ServiceResult<AcademicTermDto>>;

