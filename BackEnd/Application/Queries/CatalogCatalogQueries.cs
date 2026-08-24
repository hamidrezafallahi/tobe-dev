using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Catalog;

public record GetProgramsQuery : IRequest<ServiceResult<List<ProgramDto>>>;

public record GetProgramByIdQuery(int Id) : IRequest<ServiceResult<ProgramDto>>;

public record GetCoursesQuery(int? ProgramId) : IRequest<ServiceResult<List<CourseDto>>>;

public record GetCourseByIdQuery(int Id) : IRequest<ServiceResult<CourseDto>>;

public record GetCefrLevelsQuery : IRequest<ServiceResult<List<string>>>;

