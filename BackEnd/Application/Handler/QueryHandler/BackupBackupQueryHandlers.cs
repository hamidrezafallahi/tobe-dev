using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Backup;

public class GetBackupsQueryHandler(IBackupService backups) : IRequestHandler<GetBackupsQuery, ServiceResult<BackupListDto>>
{
    public async Task<ServiceResult<BackupListDto>> Handle(GetBackupsQuery request, CancellationToken cancellationToken)
    {
        var items = await backups.ListAsync(cancellationToken);
        return ServiceResult<BackupListDto>.Ok(new BackupListDto
        {
            Items = items.ToList(),
            TotalCount = items.Count,
            TotalBytes = items.Sum(i => i.SizeBytes),
        });
    }
}
