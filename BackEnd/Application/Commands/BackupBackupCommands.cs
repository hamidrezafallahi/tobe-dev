using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Backup;

/// <summary>Database-only plain SQL dump.</summary>
public record CreateBackupCommand : IRequest<ServiceResult<BackupFileDto>>;

public record DeleteBackupCommand(string FileName, int CurrentUserId) : IRequest<ServiceResult<BackupFileDto>>;
