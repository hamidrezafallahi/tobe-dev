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

public record GetClassLearningPathQuery(int ClassId, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassLearningPathModuleDto>>>;

public class GetClassLearningPathQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassLearningPathQuery, ServiceResult<List<ClassLearningPathModuleDto>>>
{
    public async Task<ServiceResult<List<ClassLearningPathModuleDto>>> Handle(
        GetClassLearningPathQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<ClassLearningPathModuleDto>>.NotFound("Class not found.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<ClassLearningPathModuleDto>>.NotFound("User not found.");

        var manageError = await ModuleAuth.CanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);
        var studentView = manageError is not null;

        if (studentView)
        {
            if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<List<ClassLearningPathModuleDto>>.Forbidden(manageError ?? "Forbidden.");

            var enrolled = await db.ClassEnrollments.AnyAsync(e =>
                e.ClassId == request.ClassId
                && e.StudentUserId == request.CurrentUserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended),
                cancellationToken);
            if (!enrolled)
                return ServiceResult<List<ClassLearningPathModuleDto>>.Forbidden("Not enrolled in this class.");
        }

        var moduleQuery = db.ClassModules.Where(m => m.ClassId == request.ClassId);
        if (studentView)
            moduleQuery = moduleQuery.Where(m => m.IsPublished);

        var modules = await moduleQuery
            .OrderBy(m => m.SortOrder)
            .Include(m => m.Items)
                .ThenInclude(i => i.LibraryItem)
            .Include(m => m.Items)
                .ThenInclude(i => i.GrammarLesson)
            .ToListAsync(cancellationToken);

        var result = modules.Select(m =>
        {
            var items = m.Items.OrderBy(i => i.SortOrder).AsEnumerable();
            if (studentView)
            {
                items = items.Where(i =>
                    i.ContentType != ModuleContentType.Grammar
                    || (i.GrammarLesson?.IsPublished ?? false));
            }

            return new ClassLearningPathModuleDto(
                m.Id,
                m.ClassId,
                m.Title,
                m.SortOrder,
                m.IsPublished,
                items.Select(ModuleItemMap.ToDto).ToList());
        }).ToList();

        return ServiceResult<List<ClassLearningPathModuleDto>>.Ok(result);
    }
}

public record LinkLibraryToModuleCommand(int ModuleId, int LibraryItemId, int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleContentItemDto>>;

public class LinkLibraryToModuleCommandValidator : AbstractValidator<LinkLibraryToModuleCommand>
{
    public LinkLibraryToModuleCommandValidator()
    {
        RuleFor(x => x.ModuleId).GreaterThan(0);
        RuleFor(x => x.LibraryItemId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
    }
}

public class LinkLibraryToModuleCommandHandler(IAppDbContext db)
    : IRequestHandler<LinkLibraryToModuleCommand, ServiceResult<ClassModuleContentItemDto>>
{
    public async Task<ServiceResult<ClassModuleContentItemDto>> Handle(
        LinkLibraryToModuleCommand request,
        CancellationToken cancellationToken)
    {
        var module = await db.ClassModules
            .Include(m => m.Class)
            .FirstOrDefaultAsync(m => m.Id == request.ModuleId, cancellationToken);
        if (module is null)
            return ServiceResult<ClassModuleContentItemDto>.NotFound("Module not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, module.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<ClassModuleContentItemDto>.Forbidden(auth);

        var libraryItem = await db.LibraryItems
            .FirstOrDefaultAsync(i => i.Id == request.LibraryItemId, cancellationToken);
        if (libraryItem is null)
            return ServiceResult<ClassModuleContentItemDto>.NotFound("Library item not found.");

        if (await db.ClassModuleItems.AnyAsync(i =>
                i.ModuleId == request.ModuleId && i.LibraryItemId == request.LibraryItemId,
                cancellationToken))
            return ServiceResult<ClassModuleContentItemDto>.Conflict("Library item already linked to this module.");

        var nextOrder = await db.ClassModuleItems
            .Where(i => i.ModuleId == request.ModuleId)
            .Select(i => (int?)i.SortOrder)
            .MaxAsync(cancellationToken) ?? 0;

        ClassModuleItem entity;
        try
        {
            entity = ClassModuleItem.CreateLibrary(
                module.Id, module.ClassId, libraryItem.Id, nextOrder + 1, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassModuleContentItemDto>.Failed(ex.Message);
        }

        db.ClassModuleItems.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassModuleContentItemDto>.Ok(new ClassModuleContentItemDto(
            entity.Id,
            entity.ModuleId,
            entity.ClassId,
            entity.ContentType,
            entity.SortOrder,
            libraryItem.Title,
            null,
            libraryItem.FilePath,
            libraryItem.MediaType,
            null));
    }
}

public record LinkGrammarToModuleCommand(int ModuleId, int GrammarLessonId, int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleContentItemDto>>;

public class LinkGrammarToModuleCommandValidator : AbstractValidator<LinkGrammarToModuleCommand>
{
    public LinkGrammarToModuleCommandValidator()
    {
        RuleFor(x => x.ModuleId).GreaterThan(0);
        RuleFor(x => x.GrammarLessonId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
    }
}

public class LinkGrammarToModuleCommandHandler(IAppDbContext db)
    : IRequestHandler<LinkGrammarToModuleCommand, ServiceResult<ClassModuleContentItemDto>>
{
    public async Task<ServiceResult<ClassModuleContentItemDto>> Handle(
        LinkGrammarToModuleCommand request,
        CancellationToken cancellationToken)
    {
        var module = await db.ClassModules
            .Include(m => m.Class)
            .FirstOrDefaultAsync(m => m.Id == request.ModuleId, cancellationToken);
        if (module is null)
            return ServiceResult<ClassModuleContentItemDto>.NotFound("Module not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, module.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<ClassModuleContentItemDto>.Forbidden(auth);

        var lesson = await db.GrammarLessons
            .FirstOrDefaultAsync(g => g.Id == request.GrammarLessonId, cancellationToken);
        if (lesson is null)
            return ServiceResult<ClassModuleContentItemDto>.NotFound("Grammar lesson not found.");

        if (await db.ClassModuleItems.AnyAsync(i =>
                i.ModuleId == request.ModuleId && i.GrammarLessonId == request.GrammarLessonId,
                cancellationToken))
            return ServiceResult<ClassModuleContentItemDto>.Conflict("Grammar lesson already linked to this module.");

        var nextOrder = await db.ClassModuleItems
            .Where(i => i.ModuleId == request.ModuleId)
            .Select(i => (int?)i.SortOrder)
            .MaxAsync(cancellationToken) ?? 0;

        ClassModuleItem entity;
        try
        {
            entity = ClassModuleItem.CreateGrammar(
                module.Id, module.ClassId, lesson.Id, nextOrder + 1, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassModuleContentItemDto>.Failed(ex.Message);
        }

        db.ClassModuleItems.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassModuleContentItemDto>.Ok(new ClassModuleContentItemDto(
            entity.Id,
            entity.ModuleId,
            entity.ClassId,
            entity.ContentType,
            entity.SortOrder,
            lesson.Title,
            lesson.Slug,
            lesson.PdfPath,
            null,
            lesson.IsPublished));
    }
}

public record AddExternalLinkToModuleCommand(int ModuleId, string Title, string Url, int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleContentItemDto>>;

public class AddExternalLinkToModuleCommandValidator : AbstractValidator<AddExternalLinkToModuleCommand>
{
    public AddExternalLinkToModuleCommandValidator()
    {
        RuleFor(x => x.ModuleId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassModuleItem.TitleMaxLength);
        RuleFor(x => x.Url).NotEmpty().MaximumLength(ClassModuleItem.UrlMaxLength);
    }
}

public class AddExternalLinkToModuleCommandHandler(IAppDbContext db)
    : IRequestHandler<AddExternalLinkToModuleCommand, ServiceResult<ClassModuleContentItemDto>>
{
    public async Task<ServiceResult<ClassModuleContentItemDto>> Handle(
        AddExternalLinkToModuleCommand request,
        CancellationToken cancellationToken)
    {
        var module = await db.ClassModules
            .Include(m => m.Class)
            .FirstOrDefaultAsync(m => m.Id == request.ModuleId, cancellationToken);
        if (module is null)
            return ServiceResult<ClassModuleContentItemDto>.NotFound("Module not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, module.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<ClassModuleContentItemDto>.Forbidden(auth);

        var nextOrder = await db.ClassModuleItems
            .Where(i => i.ModuleId == request.ModuleId)
            .Select(i => (int?)i.SortOrder)
            .MaxAsync(cancellationToken) ?? 0;

        ClassModuleItem entity;
        try
        {
            entity = ClassModuleItem.CreateExternalLink(
                module.Id, module.ClassId, request.Title, request.Url, nextOrder + 1, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassModuleContentItemDto>.Failed(ex.Message);
        }

        db.ClassModuleItems.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassModuleContentItemDto>.Ok(ModuleItemMap.ToDto(entity));
    }
}

public record DeleteModuleItemCommand(int ItemId, int CurrentUserId)
    : IRequest<ServiceResult<object>>;

public class DeleteModuleItemCommandHandler(IAppDbContext db)
    : IRequestHandler<DeleteModuleItemCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteModuleItemCommand request,
        CancellationToken cancellationToken)
    {
        var item = await db.ClassModuleItems
            .Include(i => i.Module)
            .ThenInclude(m => m.Class)
            .FirstOrDefaultAsync(i => i.Id == request.ItemId, cancellationToken);
        if (item is null)
            return ServiceResult<object>.NotFound("Module item not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, item.Module.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<object>.Forbidden(auth);

        item.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public record ReorderModuleItemsCommand(int ModuleId, IReadOnlyList<int> ItemIds, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassModuleContentItemDto>>>;

public class ReorderModuleItemsCommandValidator : AbstractValidator<ReorderModuleItemsCommand>
{
    public ReorderModuleItemsCommandValidator()
    {
        RuleFor(x => x.ModuleId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.ItemIds).NotEmpty();
    }
}

public class ReorderModuleItemsCommandHandler(IAppDbContext db)
    : IRequestHandler<ReorderModuleItemsCommand, ServiceResult<List<ClassModuleContentItemDto>>>
{
    public async Task<ServiceResult<List<ClassModuleContentItemDto>>> Handle(
        ReorderModuleItemsCommand request,
        CancellationToken cancellationToken)
    {
        var module = await db.ClassModules
            .Include(m => m.Class)
            .FirstOrDefaultAsync(m => m.Id == request.ModuleId, cancellationToken);
        if (module is null)
            return ServiceResult<List<ClassModuleContentItemDto>>.NotFound("Module not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, module.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<List<ClassModuleContentItemDto>>.Forbidden(auth);

        var items = await db.ClassModuleItems
            .Include(i => i.LibraryItem)
            .Include(i => i.GrammarLesson)
            .Where(i => i.ModuleId == request.ModuleId)
            .ToListAsync(cancellationToken);

        if (items.Count != request.ItemIds.Count)
            return ServiceResult<List<ClassModuleContentItemDto>>.Conflict("Item list does not match module items.");

        var itemSet = items.Select(i => i.Id).ToHashSet();
        if (request.ItemIds.Any(id => !itemSet.Contains(id))
            || request.ItemIds.Distinct().Count() != request.ItemIds.Count)
            return ServiceResult<List<ClassModuleContentItemDto>>.Conflict("Invalid item id list.");

        foreach (var item in items)
            item.SetSortOrder(10_000 + item.Id, request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);

        for (var i = 0; i < request.ItemIds.Count; i++)
        {
            var item = items.First(x => x.Id == request.ItemIds[i]);
            item.SetSortOrder(i + 1, request.CurrentUserId);
        }

        await db.SaveChangesAsync(cancellationToken);

        var ordered = items.OrderBy(i => i.SortOrder).Select(ModuleItemMap.ToDto).ToList();
        return ServiceResult<List<ClassModuleContentItemDto>>.Ok(ordered);
    }
}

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
