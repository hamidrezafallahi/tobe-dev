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

public class GetLibraryItemsQueryHandler(IUnitOfWork db)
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

        var items = await query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
            .Select(i => new LibraryItemDto(
                i.Id, i.Title, i.Description, i.MediaType, i.FilePath, i.MimeType,
                i.UploadedByUserId, (i.UploadedBy.FirstName + " " + i.UploadedBy.LastName), i.CreatedAt))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<LibraryItemDto>>.Ok(items);
    }

    private static async Task<List<int>> AssignedLibraryItemIdsAsync(
        IUnitOfWork db,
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

public class GetLibraryItemForDownloadQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetLibraryItemForDownloadQuery, ServiceResult<LibraryItemDownloadDto>>
{
    public async Task<ServiceResult<LibraryItemDownloadDto>> Handle(
        GetLibraryItemForDownloadQuery request,
        CancellationToken cancellationToken)
    {
        // Items marked public in the site library open for everyone, signed in or not.
        var publicItem = await db.LibraryItems
            .FirstOrDefaultAsync(i => i.Id == request.Id && i.IsPublic, cancellationToken);
        if (publicItem is not null)
            return ServiceResult<LibraryItemDownloadDto>.Ok(new LibraryItemDownloadDto(
                publicItem.FilePath, publicItem.MimeType, publicItem.PlaybackPath, publicItem.PlaybackMimeType));

        // 401 (not 400) so the BFF refreshes an expired session and retries; audio/video elements
        // load the file directly and cannot refresh it themselves.
        if (request.CurrentUserId is null)
            return ServiceResult<LibraryItemDownloadDto>.Failed("Unauthorized.", 401);

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<LibraryItemDownloadDto>.NotFound("User not found.");

        if (user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
        {
            var classIds = await ClassContentAccess.GetStudentViewerClassIdsAsync(
                db, request.CurrentUserId.Value, cancellationToken);
            var userId = request.CurrentUserId.Value;
            var isAllowed = await db.ClassMaterials.AnyAsync(
                    m => classIds.Contains(m.ClassId) && m.LibraryItemId == request.Id,
                    cancellationToken)
                || await db.LibraryItems.AnyAsync(
                    i => i.Id == request.Id && i.UploadedByUserId == userId,
                    cancellationToken)
                || await db.ClassMaterials.AnyAsync(
                    m => m.LibraryItemId == request.Id
                        && db.LiveSessionParticipants.Any(p => p.UserId == userId
                            && p.LiveSession.ClassId == m.ClassId
                            && p.LiveSession.Status == LiveSessionStatus.Open),
                    cancellationToken)
                || await db.ClassModuleItems.AnyAsync(
                    i => classIds.Contains(i.ClassId)
                        && i.LibraryItemId == request.Id
                        && i.Module.IsPublished,
                    cancellationToken);
            if (!isAllowed)
                return ServiceResult<LibraryItemDownloadDto>.Forbidden("Forbidden.");
        }

        var item = await db.LibraryItems
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);
        return item is null
            ? ServiceResult<LibraryItemDownloadDto>.NotFound("Library item not found.")
            : ServiceResult<LibraryItemDownloadDto>.Ok(new LibraryItemDownloadDto(
                item.FilePath, item.MimeType, item.PlaybackPath, item.PlaybackMimeType));
    }
}


