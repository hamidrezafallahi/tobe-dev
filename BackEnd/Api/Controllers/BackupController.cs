using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Backup;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Backup and restore from the panel (director and developer).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = SiteSettingsRoles.Director)]
public class BackupController(
    IMediator mediator,
    IBackupService backups,
    IAuditLogWriter audit,
    ILogger<BackupController> logger) : ControllerBase
{
    private const long MaxRestoreBytes = 4L * 1024 * 1024 * 1024;
    private const string RestoreConfirmation = "RESTORE";

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => (await mediator.Send(new GetBackupsQuery(), ct)).ToActionResult();

    /// <summary>Database-only plain SQL dump (finishes even if the browser stops waiting).</summary>
    [HttpPost]
    public async Task<IActionResult> Create()
        => (await mediator.Send(new CreateBackupCommand(), CancellationToken.None)).ToActionResult();

    /// <summary>Full backup: database + uploaded files in one zip.</summary>
    /// <remarks>Not tied to the request: if the browser stops waiting, the backup still finishes and shows up in the list.</remarks>
    [HttpPost("full")]
    public async Task<IActionResult> CreateFull()
    {
        try
        {
            return ServiceResult<BackupFileDto>.Ok(await backups.CreateFullAsync(CancellationToken.None)).ToActionResult();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ServiceResult<BackupFileDto>.Failed(ex.Message).ToActionResult();
        }
    }

    /// <summary>Replaces the database and uploads with a full backup zip. A safety backup is taken first.</summary>
    [HttpPost("restore")]
    [RequestSizeLimit(MaxRestoreBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRestoreBytes)]
    public async Task<IActionResult> Restore([FromForm] IFormFile? file, [FromForm] string? confirm, CancellationToken ct)
    {
        if (!string.Equals(confirm?.Trim(), RestoreConfirmation, StringComparison.Ordinal))
            return ServiceResult<RestoreResultDto>.Failed("برای تأیید، عبارت RESTORE را دقیق تایپ کنید.").ToActionResult();
        if (file is null || file.Length == 0)
            return ServiceResult<RestoreResultDto>.Failed("فایل بک‌آپ را انتخاب کنید.").ToActionResult();

        RestoreResultDto result;
        try
        {
            await using var stream = file.OpenReadStream();
            result = await backups.RestoreFullAsync(stream, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ServiceResult<RestoreResultDto>.Failed(ex.Message).ToActionResult();
        }

        // The audit table itself was just replaced by the backup; this row records the restore on top of it.
        // Best effort: the restored data may not even contain the current user.
        try
        {
            await audit.WriteAsync(
                AuditActions.BackupRestored, AuditEntityTypes.Backup, 0, User.GetUserId(),
                before: new { safetyBackup = result.SafetyBackupFileName },
                after: new { fileName = file.FileName, restoredFiles = result.RestoredFileCount },
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Restore succeeded but its audit row could not be written");
        }
        return ServiceResult<RestoreResultDto>.Ok(result).ToActionResult();
    }

    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
        => ServiceResult<BackupSettingsDto>.Ok(await backups.GetSettingsAsync(ct)).ToActionResult();

    [HttpPut("settings")]
    public async Task<IActionResult> SaveSettings([FromBody] BackupSettingsDto settings, CancellationToken ct)
        => ServiceResult<BackupSettingsDto>.Ok(await backups.SaveSettingsAsync(settings, ct)).ToActionResult();

    [HttpGet("{fileName}/download")]
    public async Task<IActionResult> Download(string fileName, CancellationToken ct)
    {
        var file = await backups.OpenDownloadAsync(fileName, ct);
        if (file is null)
            return NotFound();

        await backups.MarkDownloadedAsync(file.Value.FileName, ct);
        return File(file.Value.Stream, file.Value.ContentType, file.Value.FileName);
    }

    [HttpDelete("{fileName}")]
    public async Task<IActionResult> Delete(string fileName, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteBackupCommand(fileName, userId.Value), ct)).ToActionResult();
    }
}
