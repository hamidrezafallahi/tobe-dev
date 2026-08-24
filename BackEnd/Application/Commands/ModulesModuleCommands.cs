using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Modules;

public record CreateClassModuleCommand(int ClassId, string Title, int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleDto>>;

public record UpdateClassModuleCommand(
    int ModuleId,
    string Title,
    bool? IsPublished,
    int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleDto>>;

public record DeleteClassModuleCommand(int ModuleId, int CurrentUserId)
    : IRequest<ServiceResult<object>>;

public record ReorderClassModulesCommand(int ClassId, IReadOnlyList<int> ModuleIds, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassModuleDto>>>;

