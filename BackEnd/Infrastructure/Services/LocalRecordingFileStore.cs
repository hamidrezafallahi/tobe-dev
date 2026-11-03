using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>
/// Recordings under <c>Recordings:Directory</c> (default: "recordings" next to the API). In Docker this folder
/// needs its own volume so recordings survive a new image.
/// </summary>
public class LocalRecordingFileStore(IConfiguration configuration, IWebHostEnvironment env) : IRecordingFileStore
{
    private string Root
    {
        get
        {
            var configured = configuration["Recordings:Directory"];
            return Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(env.ContentRootPath, "recordings")
                : configured);
        }
    }

    public string Create(int sessionId, string extension)
    {
        var relative = Path.Combine(sessionId.ToString(), $"{Guid.NewGuid():N}{extension}").Replace('\\', '/');
        var full = Resolve(relative) ?? throw new IOException("Invalid recording path.");
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        using (new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        return relative;
    }

    public async Task<long?> WriteAtAsync(string relativePath, long offset, Stream content, CancellationToken cancellationToken = default)
    {
        var full = Resolve(relativePath) ?? throw new IOException("Invalid recording path.");
        await using var fs = new FileStream(full, FileMode.Open, FileAccess.Write, FileShare.Read);
        if (offset < 0 || offset > fs.Length)
            return null;
        fs.Position = offset;
        await content.CopyToAsync(fs, cancellationToken);
        return fs.Length;
    }

    public long Length(string relativePath)
    {
        var full = Resolve(relativePath);
        return full is not null && File.Exists(full) ? new FileInfo(full).Length : 0;
    }

    public string? FullPath(string relativePath)
    {
        var full = Resolve(relativePath);
        return full is not null && File.Exists(full) ? full : null;
    }

    public void Delete(string relativePath)
    {
        var full = Resolve(relativePath);
        try
        {
            if (full is not null && File.Exists(full))
                File.Delete(full);
        }
        catch (IOException)
        {
            // still being streamed; the row is gone, the file is cleaned up by hand
        }
    }

    private string? Resolve(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return null;
        var root = Root;
        var full = Path.GetFullPath(Path.Combine(root, relativePath));
        return full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? full : null;
    }
}
