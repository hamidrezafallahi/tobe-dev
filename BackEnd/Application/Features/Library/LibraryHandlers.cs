using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Library;

public record GetLibraryItemsQuery(int? ClassId = null) : IRequest<ServiceResult<List<LibraryItemDto>>>;

public class GetLibraryItemsQueryHandler(IAppDbContext db) : IRequestHandler<GetLibraryItemsQuery, ServiceResult<List<LibraryItemDto>>>
{
    public async Task<ServiceResult<List<LibraryItemDto>>> Handle(GetLibraryItemsQuery request, CancellationToken cancellationToken)
    {
        IQueryable<LibraryItem> query = db.LibraryItems.Include(i => i.UploadedBy);

        if (request.ClassId is int classId)
        {
            var linkedIds = db.ClassMaterials
                .Where(m => m.ClassId == classId)
                .Select(m => m.LibraryItemId);
            query = query.Where(i => linkedIds.Contains(i.Id));
        }

        var items = await query.OrderByDescending(i => i.CreatedAt)
            .Select(i => new LibraryItemDto(
                i.Id, i.Title, i.Description, i.MediaType, i.FilePath, i.MimeType,
                i.UploadedByUserId, i.UploadedBy.FullName, i.CreatedAt))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<LibraryItemDto>>.Ok(items);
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
