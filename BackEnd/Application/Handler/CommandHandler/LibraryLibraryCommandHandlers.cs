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

public class UploadLibraryItemCommandHandler(IUnitOfWork db)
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

public class DeleteLibraryItemCommandHandler(IUnitOfWork db) : IRequestHandler<DeleteLibraryItemCommand, ServiceResult<object>>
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


