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

internal static class ModuleItemMap
{
    public static ClassModuleContentItemDto ToDto(ClassModuleItem item)
    {
        if (item.ContentType == ModuleContentType.Library)
        {
            return new ClassModuleContentItemDto(
                item.Id,
                item.ModuleId,
                item.ClassId,
                item.ContentType,
                item.SortOrder,
                item.LibraryItem?.Title ?? "Library item",
                null,
                item.LibraryItem?.FilePath,
                item.LibraryItem?.MediaType,
                null);
        }

        if (item.ContentType == ModuleContentType.ExternalLink)
        {
            return new ClassModuleContentItemDto(
                item.Id,
                item.ModuleId,
                item.ClassId,
                item.ContentType,
                item.SortOrder,
                item.Title ?? "External link",
                null,
                null,
                null,
                null,
                item.Url);
        }

        return new ClassModuleContentItemDto(
            item.Id,
            item.ModuleId,
            item.ClassId,
            item.ContentType,
            item.SortOrder,
            item.GrammarLesson?.Title ?? "Grammar lesson",
            item.GrammarLesson?.Slug,
            item.GrammarLesson?.PdfPath,
            null,
            item.GrammarLesson?.IsPublished);
    }
}

