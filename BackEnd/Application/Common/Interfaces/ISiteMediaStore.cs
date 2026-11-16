namespace LanguageInstitute.Application.Common.Interfaces;

/// <summary>An image sent from the panel (the API layer turns IFormFile into this).</summary>
public sealed record SiteImageUpload(Stream Content, string FileName, string? ContentType, long Length);

/// <summary>Images used by the public site (announcement bar backgrounds), stored under wwwroot/uploads/site.</summary>
public interface ISiteMediaStore
{
    /// <summary>Saves the image under uploads/site/{folder} and returns its public path (/uploads/site/…).</summary>
    Task<string> SaveImageAsync(string folder, SiteImageUpload image, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a theme font under uploads/fonts/{fontId} and returns its public path (/uploads/fonts/{id}/...).
    /// The extension comes from the file name but must agree with the file's signature (woff2, woff, ttf, otf).
    /// </summary>
    Task<string> SaveFontAsync(int fontId, SiteImageUpload font, CancellationToken cancellationToken = default);

    /// <summary>Deletes a file previously returned by <see cref="SaveImageAsync"/>; anything else is ignored.</summary>
    Task DeleteAsync(string? publicPath, CancellationToken cancellationToken = default);
}
