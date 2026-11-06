using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.SiteContent;
using LanguageInstitute.Domain.Common;
using Microsoft.AspNetCore.Hosting;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>
/// Public-site images under wwwroot/uploads/site (served by nginx /uploads/ like the other uploads).
/// The stored name is random and its extension comes from the file signature, never from the client.
/// </summary>
public class LocalSiteMediaStore(IWebHostEnvironment env) : ISiteMediaStore
{
    private const string PublicPrefix = "/uploads/site/";

    public async Task<string> SaveImageAsync(string folder, SiteImageUpload image, CancellationToken cancellationToken = default)
    {
        var safeFolder = string.Join('/', folder
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_')
                ? part
                : throw new ArgumentException("Invalid media folder.", nameof(folder))));

        var head = new byte[12];
        var read = await ReadHeadAsync(image.Content, head, cancellationToken);
        var extension = SiteImageRules.ExtensionFromSignature(head.AsSpan(0, read))
            ?? throw new DomainException($"The selected file is not a {SiteImageRules.AllowedTypesHint} image.");

        var directory = Path.Combine(UploadsRoot(), "site", Path.Combine(safeFolder.Split('/')));
        Directory.CreateDirectory(directory);
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(directory, storedName);

        try
        {
            await using var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await target.WriteAsync(head.AsMemory(0, read), cancellationToken);
            await image.Content.CopyToAsync(target, cancellationToken);
            if (target.Length > SiteImageRules.MaxBytes)
                throw new DomainException($"The image can be at most {SiteImageRules.MaxBytes / (1024 * 1024)} MB.");
        }
        catch
        {
            TryDelete(fullPath);
            throw;
        }

        return $"{PublicPrefix}{safeFolder}/{storedName}";
    }

    public Task DeleteAsync(string? publicPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicPath) || !publicPath.StartsWith(PublicPrefix, StringComparison.Ordinal))
            return Task.CompletedTask;

        var siteRoot = Path.GetFullPath(Path.Combine(UploadsRoot(), "site")) + Path.DirectorySeparatorChar;
        var relative = publicPath[PublicPrefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(siteRoot, relative));
        if (fullPath.StartsWith(siteRoot, StringComparison.Ordinal))
            TryDelete(fullPath);
        return Task.CompletedTask;
    }

    private static void TryDelete(string fullPath)
    {
        try
        {
            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // best effort: an orphaned image is harmless
        }
    }

    private string UploadsRoot() =>
        Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "uploads");

    private static async Task<int> ReadHeadAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var n = await stream.ReadAsync(buffer.AsMemory(total), ct);
            if (n == 0)
                break;
            total += n;
        }
        return total;
    }
}
