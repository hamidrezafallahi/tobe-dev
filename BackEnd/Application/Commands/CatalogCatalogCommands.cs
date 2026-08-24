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

public record CreateProgramCommand(string Name, string Code, string? Description, int? CurrentUserId)
    : IRequest<ServiceResult<ProgramDto>>;

public record UpdateProgramCommand(
    int Id,
    string Name,
    string Code,
    string? Description,
    bool IsActive,
    int? CurrentUserId) : IRequest<ServiceResult<ProgramDto>>;

public record DeleteProgramCommand(int Id, int? CurrentUserId)
    : IRequest<ServiceResult<object>>;

public record CreateCourseCommand(
    int ProgramId,
    string Name,
    string LevelCode,
    int DefaultCapacity,
    int? DefaultSessionCount,
    int DefaultDurationMinutes,
    string? SyllabusSummary,
    int? CurrentUserId) : IRequest<ServiceResult<CourseDto>>;

public record UpdateCourseCommand(
    int Id,
    string Name,
    string LevelCode,
    int DefaultCapacity,
    int? DefaultSessionCount,
    int DefaultDurationMinutes,
    string? SyllabusSummary,
    bool IsActive,
    int? CurrentUserId) : IRequest<ServiceResult<CourseDto>>;

public record DeleteCourseCommand(int Id, int? CurrentUserId)
    : IRequest<ServiceResult<object>>;

