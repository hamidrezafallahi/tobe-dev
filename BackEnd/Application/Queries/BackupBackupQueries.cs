using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Backup;

/// <summary>Backup files on the server, newest first.</summary>
public record GetBackupsQuery : IRequest<ServiceResult<BackupListDto>>;
