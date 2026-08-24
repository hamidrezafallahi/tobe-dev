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

public record LinkLibraryToModuleCommand(int ModuleId, int LibraryItemId, int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleContentItemDto>>;

public record LinkGrammarToModuleCommand(int ModuleId, int GrammarLessonId, int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleContentItemDto>>;

public record AddExternalLinkToModuleCommand(int ModuleId, string Title, string Url, int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleContentItemDto>>;

public record DeleteModuleItemCommand(int ItemId, int CurrentUserId)
    : IRequest<ServiceResult<object>>;

public record ReorderModuleItemsCommand(int ModuleId, IReadOnlyList<int> ItemIds, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassModuleContentItemDto>>>;

