using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Authorization;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Library;

public record GetLibraryItemsQuery(int CurrentUserId, int? ClassId = null)
    : IRequest<ServiceResult<List<LibraryItemDto>>>;

public class GetLibraryItemsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetLibraryItemsQuery, ServiceResult<List<LibraryItemDto>>>
{
    public async Task<ServiceResult<List<LibraryItemDto>>> Handle(
        GetLibraryItemsQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<LibraryItemDto>>.NotFound("User not found.");

        var role = user.Role.Name;
        var canBrowseCatalog = RoleNames.AdminRoles.Contains(role, StringComparer.OrdinalIgnoreCase)
            || role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase);

        IQueryable<LibraryItem> query = db.LibraryItems.Include(i => i.UploadedBy);

        if (canBrowseCatalog)
        {
            if (request.ClassId is int classId)
            {
                var linkedIds = db.ClassMaterials
                    .Where(m => m.ClassId == classId)
                    .Select(m => m.LibraryItemId);
                query = query.Where(i => linkedIds.Contains(i.Id));
            }
        }
        else if (role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
        {
            var classIds = await ClassContentAccess.GetStudentViewerClassIdsAsync(
                db, request.CurrentUserId, cancellationToken);

            if (request.ClassId is int classId)
            {
                if (!classIds.Contains(classId))
                    return ServiceResult<List<LibraryItemDto>>.Forbidden("Not enrolled in this class.");
                classIds = [classId];
            }

            var allowedIds = await AssignedLibraryItemIdsAsync(db, classIds, cancellationToken);
            query = query.Where(i => allowedIds.Contains(i.Id));
        }
        else
        {
            return ServiceResult<List<LibraryItemDto>>.Forbidden("Forbidden.");
        }

        var items = await query.OrderByDescending(i => i.CreatedAt)
            .Select(i => new LibraryItemDto(
                i.Id, i.Title, i.Description, i.MediaType, i.FilePath, i.MimeType,
                i.UploadedByUserId, i.UploadedBy.FullName, i.CreatedAt))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<LibraryItemDto>>.Ok(items);
    }

    private static async Task<List<int>> AssignedLibraryItemIdsAsync(
        IAppDbContext db,
        List<int> classIds,
        CancellationToken cancellationToken)
    {
        if (classIds.Count == 0)
            return [];

        var fromMaterials = await db.ClassMaterials
            .Where(m => classIds.Contains(m.ClassId))
            .Select(m => m.LibraryItemId)
            .ToListAsync(cancellationToken);

        var fromPublishedModules = await db.ClassModuleItems
            .Where(i => classIds.Contains(i.ClassId)
                && i.LibraryItemId != null
                && i.Module.IsPublished)
            .Select(i => i.LibraryItemId!.Value)
            .ToListAsync(cancellationToken);

        return fromMaterials.Concat(fromPublishedModules).Distinct().ToList();
    }
}

public record UploadLibraryItemCommand(
    string Title,
    string? Description,
    MediaType MediaType,
    string FilePath,
    string MimeType,
    int UploadedByUserId) : IRequest<ServiceResult<LibraryItemDto>>;

public class UploadLibraryItemCommandValidator : AbstractValidator<UploadLibraryItemCommand>
{
    public UploadLibraryItemCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.FilePath).NotEmpty();
        RuleFor(x => x.MimeType).NotEmpty();
        RuleFor(x => x.UploadedByUserId).GreaterThan(0);
    }
}

public class UploadLibraryItemCommandHandler(IAppDbContext db)
    : IRequestHandler<UploadLibraryItemCommand, ServiceResult<LibraryItemDto>>
{
    public async Task<ServiceResult<LibraryItemDto>> Handle(UploadLibraryItemCommand request, CancellationToken cancellationToken)
    {
        var uploader = await db.Users.FirstOrDefaultAsync(u => u.Id == request.UploadedByUserId, cancellationToken);
        if (uploader is null)
            return ServiceResult<LibraryItemDto>.Failed("Uploader not found.");

        var item = LibraryItem.Create(
            request.Title, request.MediaType, request.FilePath, request.MimeType,
            request.UploadedByUserId, request.Description, request.UploadedByUserId);
        db.LibraryItems.Add(item);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<LibraryItemDto>.Ok(new LibraryItemDto(
            item.Id, item.Title, item.Description, item.MediaType, item.FilePath, item.MimeType,
            item.UploadedByUserId, uploader.FullName, item.CreatedAt));
    }
}

public record DeleteLibraryItemCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

public class DeleteLibraryItemCommandHandler(IAppDbContext db) : IRequestHandler<DeleteLibraryItemCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteLibraryItemCommand request, CancellationToken cancellationToken)
    {
        var item = await db.LibraryItems.FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);
        if (item is null)
            return ServiceResult<object>.Failed("Library item not found.");

        item.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}
