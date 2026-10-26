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
public class LibraryController(IMediator mediator, IWebHostEnvironment env, ILogger<LibraryController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? classId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetLibraryItemsQuery(userId.Value, classId), ct)).ToActionResult();
    }

    /// <summary>Site library: public items plus class-only items (locked unless the viewer belongs to the class).</summary>
    [HttpGet("catalog")]
    [AllowAnonymous]
    public async Task<IActionResult> Catalog(CancellationToken ct)
    {
        var result = await mediator.Send(new LanguageInstitute.Application.Features.Classroom.GetLibraryCatalogQuery(User.GetUserId()), ct);
        if (result.IsSuccess && result.Data is not null)
        {
            result.Data = result.Data
                .Select(i => i with { SizeBytes = FileSize(i.FilePath) })
                .ToList();
        }
        return result.ToActionResult();
    }

    [HttpGet("admin")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Admin(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await mediator.Send(new LanguageInstitute.Application.Features.Classroom.GetLibraryAdminQuery(userId.Value), ct);
        if (result.IsSuccess && result.Data is not null)
            result.Data = result.Data.Select(i => i with { SizeBytes = FileSize(i.FilePath) }).ToList();
        return result.ToActionResult();
    }

    [HttpPut("{id:int}/visibility")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> SetVisibility(int id, [FromBody] LibraryVisibilityRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new LanguageInstitute.Application.Features.Classroom.SetLibraryVisibilityCommand(
            userId.Value, id, request.IsPublic, request.Level), ct)).ToActionResult();
    }

    /// <summary>Best-effort file size from wwwroot (null when the file is missing or remote).</summary>
    private long? FileSize(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return null;
        var relativePath = filePath.TrimStart('/', '\\');
        if (Uri.TryCreate(filePath, UriKind.Absolute, out var parsedUri))
            relativePath = parsedUri.AbsolutePath.TrimStart('/');
        var segments = relativePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment is "." or ".."))
            return null;
        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var fullPath = Path.GetFullPath(Path.Combine([webRoot, ..segments]));
        return System.IO.File.Exists(fullPath) ? new FileInfo(fullPath).Length : null;
    }

    [HttpGet("{id:int}/download")]
    [AllowAnonymous]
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
    [RequestSizeLimit(LibraryFileStore.MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LibraryFileStore.MaxUploadBytes)]
    public async Task<IActionResult> UploadFile([FromForm] UploadLibraryFileRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
    var title = request.Title?.Trim() ?? "";
    if (string.IsNullOrWhiteSpace(title))
        return BadRequest(new { isSuccess = false, error = "Title is required." });
        if (request.File is null || request.File.Length <= 0)
            return BadRequest(new { isSuccess = false, error = "File is required." });
    if (!LibraryFileStore.TryResolveMediaType(request.MediaType, request.File.FileName, request.File.ContentType, out var mediaType))
        return BadRequest(new { isSuccess = false, error = "Media type is invalid." });

        var mimeType = string.IsNullOrWhiteSpace(request.File.ContentType)
            ? "application/octet-stream"
            : request.File.ContentType;
        string filePath;
        try
        {
            filePath = await LibraryFileStore.SaveAsync(env, request.File, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Library upload could not be saved to {UploadsRoot}", LibraryFileStore.UploadsRoot(env));
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { isSuccess = false, error = LibraryFileStore.SaveFailedError });
        }

        return (await mediator.Send(new UploadLibraryItemCommand(
        title, request.Description?.Trim(), mediaType, filePath, mimeType, userId.Value), ct))
            .ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteLibraryItemCommand(id, User.GetUserId()), ct)).ToActionResult();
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

public record LibraryVisibilityRequest(bool IsPublic, string? Level);
