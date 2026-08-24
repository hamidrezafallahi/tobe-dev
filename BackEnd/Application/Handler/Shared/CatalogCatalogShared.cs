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

internal static class CatalogMap
{
    public static ProgramDto ToDto(AcademicProgram p) => new(
        p.Id,
        p.Name,
        p.Code,
        p.Description,
        p.IsActive,
        p.Courses?.Count(c => !c.IsDeleted) ?? 0);

    public static CourseDto ToDto(Course c) => new(
        c.Id,
        c.ProgramId,
        c.Program?.Name ?? string.Empty,
        c.Program?.Code ?? string.Empty,
        c.Name,
        c.LevelCode,
        c.DefaultCapacity,
        c.DefaultSessionCount,
        c.DefaultDurationMinutes,
        c.SyllabusSummary,
        c.IsActive);
}

