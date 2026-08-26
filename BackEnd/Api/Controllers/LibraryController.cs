using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Library;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LibraryController(IMediator mediator, IWebHostEnvironment env) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? classId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetLibraryItemsQuery(userId.Value, classId), ct)).ToActionResult();
    }

    [HttpGet("{id:int}/download")]
    public async Task<IActionResult> Download(int id, CancellationToken ct)
    {
        var result = await mediator.Send(
            new GetLibraryItemForDownloadQuery(id, User.GetUserId()), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();

        var relativePath = result.Data.FilePath.TrimStart('/', '\\');
        if (Uri.TryCreate(result.Data.FilePath, UriKind.Absolute, out var parsedUri))
            relativePath = parsedUri.AbsolutePath.TrimStart('/');

        var segments = relativePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment is "." or ".."))
            return NotFound();

        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var fullPath = Path.GetFullPath(Path.Combine([webRoot, ..segments]));
        var normalizedRoot = Path.GetFullPath(webRoot).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase)
            || !System.IO.File.Exists(fullPath))
            return NotFound();

        return PhysicalFile(
            fullPath,
            string.IsNullOrWhiteSpace(result.Data.MimeType)
                ? "application/octet-stream"
                : result.Data.MimeType,
            Path.GetFileName(fullPath),
            enableRangeProcessing: true);
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> UploadMetadata([FromBody] UploadLibraryRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return (await mediator.Send(new UploadLibraryItemCommand(
            request.Title, request.Description, request.MediaType, request.FilePath, request.MimeType, userId.Value), ct))
            .ToActionResult();
    }

    [HttpPost("upload")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> UploadFile([FromForm] UploadLibraryFileRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
    var title = request.Title?.Trim() ?? "";
    if (string.IsNullOrWhiteSpace(title))
        return BadRequest(new { isSuccess = false, error = "Title is required." });
        if (request.File is null || request.File.Length <= 0)
            return BadRequest(new { isSuccess = false, error = "File is required." });
    if (!TryResolveMediaType(request.MediaType, request.File.FileName, request.File.ContentType, out var mediaType))
        return BadRequest(new { isSuccess = false, error = "Media type is invalid." });

        var mimeType = string.IsNullOrWhiteSpace(request.File.ContentType)
            ? "application/octet-stream"
            : request.File.ContentType;
        var filePath = await SaveLibraryFileAsync(request.File, ct);

        return (await mediator.Send(new UploadLibraryItemCommand(
        title, request.Description?.Trim(), mediaType, filePath, mimeType, userId.Value), ct))
            .ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteLibraryItemCommand(id, User.GetUserId()), ct)).ToActionResult();

    private async Task<string> SaveLibraryFileAsync(IFormFile file, CancellationToken ct)
    {
        var uploadsRoot = Path.Combine(
            env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"),
            "uploads",
            "library");
        Directory.CreateDirectory(uploadsRoot);

        var originalName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(originalName))
            originalName = "upload.bin";

        foreach (var c in Path.GetInvalidFileNameChars())
            originalName = originalName.Replace(c, '_');

        var storedName = $"{Guid.NewGuid():N}_{originalName}";
        var fullPath = Path.Combine(uploadsRoot, storedName);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream, ct);

        return $"/uploads/library/{storedName}";
    }

private static bool TryResolveMediaType(
    string? rawMediaType,
    string? fileName,
    string? mimeType,
    out MediaType mediaType)
{
    if (!string.IsNullOrWhiteSpace(rawMediaType))
    {
        var normalized = rawMediaType.Trim();
        if (normalized.Equals("other", StringComparison.OrdinalIgnoreCase))
        {
            mediaType = MediaType.Document;
            return true;
        }

        if (Enum.TryParse<MediaType>(normalized, ignoreCase: true, out mediaType))
            return true;
    }

    var probe = $"{mimeType ?? ""} {fileName ?? ""}".ToLowerInvariant();
    if (probe.Contains("pdf"))
    {
        mediaType = MediaType.Pdf;
        return true;
    }
    if (probe.Contains("audio") || probe.EndsWith(".mp3") || probe.EndsWith(".wav") || probe.EndsWith(".m4a") || probe.EndsWith(".ogg"))
    {
        mediaType = MediaType.Audio;
        return true;
    }
    if (probe.Contains("video") || probe.EndsWith(".mp4") || probe.EndsWith(".webm") || probe.EndsWith(".mov") || probe.EndsWith(".mkv"))
    {
        mediaType = MediaType.Video;
        return true;
    }

    mediaType = MediaType.Document;
    return true;
}
}

public record UploadLibraryRequest(
    string Title,
    string? Description,
    MediaType MediaType,
    string FilePath,
    string MimeType);

public class UploadLibraryFileRequest
{
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? MediaType { get; init; }
    public IFormFile? File { get; init; }
}
