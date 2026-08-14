using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Hosting;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>Local volume under wwwroot/uploads. Size/MIME gated by SubmissionFileRules (P039).</summary>
public class LocalSubmissionFileStore(IWebHostEnvironment env) : ISubmissionFileStore
{
    public async Task<string> SaveAsync(
        int assignmentId,
        int studentUserId,
        string originalFileName,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var uploadsRoot = Path.Combine(
            env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"),
            "uploads",
            "submissions",
            assignmentId.ToString(),
            studentUserId.ToString());
        Directory.CreateDirectory(uploadsRoot);

        var safeName = SanitizeFileName(originalFileName);
        var storedName = $"{Guid.NewGuid():N}_{safeName}";
        var fullPath = Path.Combine(uploadsRoot, storedName);

        await using (var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await content.CopyToAsync(fs, cancellationToken);
        }

        return $"/uploads/submissions/{assignmentId}/{studentUserId}/{storedName}";
    }

    private static string SanitizeFileName(string originalFileName)
    {
        var name = Path.GetFileName(originalFileName);
        if (string.IsNullOrWhiteSpace(name))
            name = "upload.bin";

        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');

        const int maxLen = 80;
        if (name.Length <= maxLen)
            return name;

        var ext = Path.GetExtension(name);
        var stemLen = Math.Max(1, maxLen - ext.Length);
        return string.Concat(name.AsSpan(0, stemLen), ext);
    }
}
