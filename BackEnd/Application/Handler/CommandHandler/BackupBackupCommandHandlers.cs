using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;

namespace LanguageInstitute.Application.Features.Backup;

public class CreateBackupCommandHandler(IBackupService backups)
    : IRequestHandler<CreateBackupCommand, ServiceResult<BackupFileDto>>
{
    /// <summary>A failed backup is mapped centrally: the user gets a fixed sentence and the log gets the tool output.</summary>
    public async Task<ServiceResult<BackupFileDto>> Handle(CreateBackupCommand request, CancellationToken cancellationToken)
    {
        return ServiceResult<BackupFileDto>.Ok(await backups.CreateAsync(cancellationToken));
    }
}

public class DeleteBackupCommandHandler(IBackupService backups, IAuditLogWriter audit)
    : IRequestHandler<DeleteBackupCommand, ServiceResult<BackupFileDto>>
{
    public async Task<ServiceResult<BackupFileDto>> Handle(DeleteBackupCommand request, CancellationToken cancellationToken)
    {
        if (!await backups.DeleteAsync(request.FileName, cancellationToken))
            return ServiceResult<BackupFileDto>.NotFound("Backup file not found.");

        await audit.WriteAsync(
            AuditActions.BackupDeleted, AuditEntityTypes.Backup, 0, request.CurrentUserId,
            before: new { fileName = request.FileName }, after: null, cancellationToken);
        return ServiceResult<BackupFileDto>.Ok(new BackupFileDto { FileName = request.FileName });
    }
}
