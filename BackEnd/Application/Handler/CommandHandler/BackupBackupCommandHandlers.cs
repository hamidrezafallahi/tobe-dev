using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;

namespace LanguageInstitute.Application.Features.Backup;

public class CreateBackupCommandHandler(IBackupService backups)
    : IRequestHandler<CreateBackupCommand, ServiceResult<BackupFileDto>>
{
    public async Task<ServiceResult<BackupFileDto>> Handle(CreateBackupCommand request, CancellationToken cancellationToken)
    {
        try
        {
            return ServiceResult<BackupFileDto>.Ok(await backups.CreateAsync(cancellationToken));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ServiceResult<BackupFileDto>.Failed(ex.Message);
        }
    }
}

public class DeleteBackupCommandHandler(IBackupService backups, IAuditLogWriter audit)
    : IRequestHandler<DeleteBackupCommand, ServiceResult<BackupFileDto>>
{
    public async Task<ServiceResult<BackupFileDto>> Handle(DeleteBackupCommand request, CancellationToken cancellationToken)
    {
        bool deleted;
        try
        {
            deleted = await backups.DeleteAsync(request.FileName, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ServiceResult<BackupFileDto>.Failed(ex.Message);
        }

        if (!deleted)
            return ServiceResult<BackupFileDto>.NotFound("فایل بک‌آپ پیدا نشد.");

        await audit.WriteAsync(
            AuditActions.BackupDeleted, AuditEntityTypes.Backup, 0, request.CurrentUserId,
            before: new { fileName = request.FileName }, after: null, cancellationToken);
        return ServiceResult<BackupFileDto>.Ok(new BackupFileDto { FileName = request.FileName });
    }
}
