using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.SiteContent;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

internal static class SiteSettingsRoles
{
    /// <summary>Site content (FAQ, announcement bar, contact inbox): the people who edit the public site.</summary>
    public const string Content = PublicSiteRoles.Staff;

    /// <summary>Site-wide settings (theme) and backups: the director, plus the developer superuser.</summary>
    public const string Director = $"{RoleNames.Director},{RoleNames.Developer}";

    public static bool IsContentEditor(System.Security.Claims.ClaimsPrincipal user) =>
        user.IsInRole(RoleNames.Director) || user.IsInRole(RoleNames.Staff) || user.IsInRole(RoleNames.Developer);
}

/// <summary>Show / hide (or publish / unpublish) one row.</summary>
public record ActiveRequest(int Id, bool IsActive);

/// <summary>Frequently asked questions. Visitors read published ones; staff write, publish and order them.</summary>
[ApiController]
[Route("api/[controller]")]
public class FaqsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? q,
        [FromQuery] bool? onlyActives,
        CancellationToken ct,
        [FromQuery] bool newest = false,
        [FromQuery] bool? published = null)
        => (await mediator.Send(new GetFaqsQuery(page, pageSize, q, onlyActives, SiteSettingsRoles.IsContentEditor(User), newest, published), ct))
            .ToActionResult();

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => (await mediator.Send(new GetFaqByIdQuery(id, SiteSettingsRoles.IsContentEditor(User)), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Create([FromBody] FaqRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreateFaqCommand(
            request.Question ?? string.Empty, request.Answer ?? string.Empty, request.DisplayOrder, request.IsActive, userId.Value), ct))
            .ToActionResult();
    }

    [HttpPut]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Update([FromBody] FaqRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdateFaqCommand(
            request.Id, request.Question, request.Answer, request.DisplayOrder, userId.Value), ct))
            .ToActionResult();
    }

    [HttpPut("active")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Active([FromBody] ActiveRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SetFaqActiveCommand(request.Id, request.IsActive, userId.Value), ct)).ToActionResult();
    }

    /// <summary>Saves a new order: the ids in display order.</summary>
    [HttpPut("order")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Reorder([FromBody] ReorderRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new ReorderFaqsCommand(request.Ids ?? [], userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteFaqCommand(id, userId.Value), ct)).ToActionResult();
    }
}

/// <summary>The «تماس با ما» form. Anyone can send; staff read, note and review.</summary>
[ApiController]
[Route("api/[controller]")]
public class ContactRequestsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? q,
        [FromQuery] bool? isReviewed,
        CancellationToken ct)
        => (await mediator.Send(new GetContactRequestsQuery(page, pageSize, q, isReviewed), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => (await mediator.Send(new GetContactRequestByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    public async Task<IActionResult> Create([FromBody] CreateContactRequestRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateContactRequestCommand(
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Email,
            request.Address,
            request.PreferredContactTime,
            request.Message,
            request.Website,
            User.GetUserId()), ct)).ToActionResult();

    [HttpPut]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Update([FromBody] UpdateContactRequestRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdateContactRequestCommand(
            request.Id,
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Email,
            request.Address,
            request.PreferredContactTime,
            request.Message,
            request.IsReviewed,
            request.AdminNote,
            userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteContactRequestCommand(id, userId.Value), ct)).ToActionResult();
    }
}

/// <summary>The strip above the public header. Anyone reads the current bar; staff manage them (multipart for the image).</summary>
[ApiController]
[Route("api/[controller]")]
public class AnnouncementBarsController(IMediator mediator) : ControllerBase
{
    private const long MaxFormBytes = 4 * 1024 * 1024;

    /// <summary>The bar to show right now, or data = null.</summary>
    [HttpGet("current")]
    [AllowAnonymous]
    public async Task<IActionResult> Current(CancellationToken ct)
        => (await mediator.Send(new GetCurrentAnnouncementBarQuery(), ct)).ToActionResult();

    [HttpGet]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? q,
        [FromQuery] bool? onlyActives,
        CancellationToken ct)
        => (await mediator.Send(new GetAnnouncementBarsQuery(page, pageSize, q, onlyActives), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => (await mediator.Send(new GetAnnouncementBarByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    [RequestSizeLimit(MaxFormBytes)]
    public async Task<IActionResult> Create([FromForm] AnnouncementBarForm form, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        await using var image = form.BackgroundImage is { Length: > 0 } file ? file.OpenReadStream() : null;
        return (await mediator.Send(new CreateAnnouncementBarCommand(
            form.MessageFa, form.MessageEn, form.LinkUrl, form.BackgroundColor, form.TextColor, form.HeightPx,
            form.StartsAt, form.EndsAt, form.DisplayOrder, form.IsActive,
            ToUpload(form.BackgroundImage, image), userId.Value), ct)).ToActionResult();
    }

    [HttpPut]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    [RequestSizeLimit(MaxFormBytes)]
    public async Task<IActionResult> Update([FromForm] AnnouncementBarForm form, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        await using var image = form.BackgroundImage is { Length: > 0 } file ? file.OpenReadStream() : null;
        return (await mediator.Send(new UpdateAnnouncementBarCommand(
            form.Id, form.MessageFa, form.MessageEn, form.LinkUrl, form.BackgroundColor, form.TextColor, form.HeightPx,
            form.StartsAt, form.EndsAt, form.DisplayOrder, form.IsActive, form.RemoveBackgroundImage,
            ToUpload(form.BackgroundImage, image), userId.Value), ct)).ToActionResult();
    }

    [HttpPut("active")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Active([FromBody] ActiveRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SetAnnouncementBarActiveCommand(request.Id, request.IsActive, userId.Value), ct))
            .ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteAnnouncementBarCommand(id, userId.Value), ct)).ToActionResult();
    }

    private static SiteImageUpload? ToUpload(IFormFile? file, Stream? content) =>
        file is null || content is null ? null : new SiteImageUpload(content, file.FileName, file.ContentType, file.Length);
}

/// <summary>Site colour palettes. Anyone reads the active theme; the director manages them.</summary>
[ApiController]
[Route("api/[controller]")]
public class ThemeSettingsController(IMediator mediator) : ControllerBase
{
    /// <summary>The live palette the site paints itself with (404 when none is active).</summary>
    [HttpGet("active")]
    [AllowAnonymous]
    public async Task<IActionResult> GetActive(CancellationToken ct)
        => (await mediator.Send(new GetActiveThemeSettingQuery(), ct)).ToActionResult();

    [HttpGet]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? q,
        [FromQuery] bool? onlyActives,
        CancellationToken ct)
        => (await mediator.Send(new GetThemeSettingsQuery(page, pageSize, q, onlyActives), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => (await mediator.Send(new GetThemeSettingByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> Create([FromBody] ThemeSettingRequest r, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreateThemeSettingCommand(
            r.Name, r.PrimaryColor, r.SecondaryColor, r.HighlightColor, r.NeutralColor,
            r.SuccessColor, r.ErrorColor, r.WarningColor, r.InfoColor,
            r.SurfaceColor, r.SurfaceMutedColor, r.BorderColor, r.TextColor, r.TextMutedColor,
            r.FontFamily, r.HeadingFontFamily, r.BodyTextSize, r.BodyTextSizePx, r.HeadingTextSize, r.HeadingTextSizePx,
            r.BodyFontWeight, r.HeadingFontWeight,
            userId.Value), ct))
            .ToActionResult();
    }

    [HttpPut]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> Update([FromBody] ThemeSettingRequest r, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdateThemeSettingCommand(
            r.Id, r.Name, r.PrimaryColor, r.SecondaryColor, r.HighlightColor, r.NeutralColor,
            r.SuccessColor, r.ErrorColor, r.WarningColor, r.InfoColor,
            r.SurfaceColor, r.SurfaceMutedColor, r.BorderColor, r.TextColor, r.TextMutedColor,
            r.FontFamily, r.HeadingFontFamily, r.BodyTextSize, r.BodyTextSizePx, r.HeadingTextSize, r.HeadingTextSizePx,
            r.BodyFontWeight, r.HeadingFontWeight,
            userId.Value), ct))
            .ToActionResult();
    }

    /// <summary>Activating one theme deactivates every other one.</summary>
    [HttpPut("active")]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> Active([FromBody] ActiveRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SetThemeSettingActiveCommand(request.Id, request.IsActive, userId.Value), ct))
            .ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteThemeSettingCommand(id, userId.Value), ct)).ToActionResult();
    }
}

/// <summary>Fonts the director uploads in the theme studio. Anyone reads the active ones (the site needs them for @font-face).</summary>
[ApiController]
[Route("api/[controller]")]
public class CustomFontsController(IMediator mediator) : ControllerBase
{
    private const long MaxFormBytes = 6 * 1024 * 1024;

    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<IActionResult> Public(CancellationToken ct)
        => (await mediator.Send(new GetPublicCustomFontsQuery(), ct)).ToActionResult();

    [HttpGet]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? q,
        [FromQuery] bool? onlyActives,
        CancellationToken ct)
        => (await mediator.Send(new GetCustomFontsQuery(page, pageSize, q, onlyActives), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => (await mediator.Send(new GetCustomFontByIdQuery(id), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    [RequestSizeLimit(MaxFormBytes)]
    public async Task<IActionResult> Create([FromForm] CustomFontForm form, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        await using var content = form.FontFile is { Length: > 0 } file ? file.OpenReadStream() : null;
        return (await mediator.Send(new CreateCustomFontCommand(
            form.NameFa, form.NameEn, form.Category, ToUpload(form.FontFile, content), userId.Value), ct)).ToActionResult();
    }

    [HttpPut]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    [RequestSizeLimit(MaxFormBytes)]
    public async Task<IActionResult> Update([FromForm] CustomFontForm form, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        await using var content = form.FontFile is { Length: > 0 } file ? file.OpenReadStream() : null;
        return (await mediator.Send(new UpdateCustomFontCommand(
            form.Id, form.NameFa, form.NameEn, form.Category, ToUpload(form.FontFile, content), userId.Value), ct)).ToActionResult();
    }

    [HttpPut("active")]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> Active([FromBody] ActiveRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new SetCustomFontActiveCommand(request.Id, request.IsActive, userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteCustomFontCommand(id, userId.Value), ct)).ToActionResult();
    }

    private static SiteImageUpload? ToUpload(IFormFile? file, Stream? content) =>
        file is null || content is null ? null : new SiteImageUpload(content, file.FileName, file.ContentType, file.Length);
}

public record FaqRequest(int Id, string? Question, string? Answer, int? DisplayOrder, bool? IsActive);

public record ReorderRequest(List<int>? Ids);

public record CreateContactRequestRequest(
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Address,
    string? PreferredContactTime,
    string? Message,
    string? Website);

public record UpdateContactRequestRequest(
    int Id,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Address,
    string? PreferredContactTime,
    string? Message,
    bool? IsReviewed,
    string? AdminNote);

public class AnnouncementBarForm
{
    public int Id { get; init; }
    public string? MessageFa { get; init; }
    public string? MessageEn { get; init; }
    public string? LinkUrl { get; init; }
    public string? BackgroundColor { get; init; }
    public string? TextColor { get; init; }
    public int? HeightPx { get; init; }
    public DateTime? StartsAt { get; init; }
    public DateTime? EndsAt { get; init; }
    public int? DisplayOrder { get; init; }
    public bool? IsActive { get; init; }
    public IFormFile? BackgroundImage { get; init; }
    public bool RemoveBackgroundImage { get; init; }
}

public record ThemeSettingRequest(
    int Id,
    string? Name,
    string? PrimaryColor,
    string? SecondaryColor,
    string? HighlightColor,
    string? NeutralColor,
    string? SuccessColor,
    string? ErrorColor,
    string? WarningColor,
    string? InfoColor,
    string? SurfaceColor,
    string? SurfaceMutedColor,
    string? BorderColor,
    string? TextColor,
    string? TextMutedColor,
    string? FontFamily,
    string? HeadingFontFamily,
    string? BodyTextSize,
    int? BodyTextSizePx,
    string? HeadingTextSize,
    int? HeadingTextSizePx,
    int? BodyFontWeight = null,
    int? HeadingFontWeight = null);

public class CustomFontForm
{
    public int Id { get; init; }
    public string? NameFa { get; init; }
    public string? NameEn { get; init; }
    public string? Category { get; init; }
    public IFormFile? FontFile { get; init; }
}
