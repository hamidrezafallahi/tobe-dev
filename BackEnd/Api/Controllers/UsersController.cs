using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Users;
using MediatR;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
public class UsersController(IMediator mediator, IServiceScopeFactory scopeFactory) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? role, CancellationToken ct)
        => (await mediator.Send(new GetUsersQuery(role), ct)).ToActionResult();

    /// <summary>Download all accounts in the user directory as an Excel workbook.</summary>
    [HttpGet("export.xlsx")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, UsersWorkbookExport.ContentType)]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var result = await mediator.Send(new GetUsersQuery(), ct);
        if (!result.IsSuccess || result.Data is null)
            return result.ToActionResult();

        return File(UsersWorkbookExport.Write(result.Data, ct), UsersWorkbookExport.ContentType, "users.xlsx");
    }

    [HttpGet("template.xlsx")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Template()
        => File(UsersWorkbookExport.Template(), UsersWorkbookExport.ContentType, "users-import-template.xlsx");

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetUserByIdQuery(id), ct)).ToActionResult();

    [HttpGet("{id:int}/login-identity")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetLoginIdentity(int id, CancellationToken ct)
        => (await mediator.Send(new GetUserLoginIdentityQuery(id, User.GetUserId()), ct)).ToActionResult();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateUserCommand(
            request.Email, request.Password, request.FullName, request.Role, request.Phone, User.GetUserId(), request.IsForeignNational, request.Username), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateUserRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateUserCommand(
            id, request.FullName, request.Phone, request.Role, request.IsActive, request.NewPassword, User.GetUserId(),
            Email: request.Email, EmailSpecified: request.EmailSpecified, PhoneSpecified: request.PhoneSpecified,
            FullNameSpecified: request.FullNameSpecified, IsActiveSpecified: request.IsActiveSpecified,
            IsForeignNational: request.IsForeignNational, Username: request.Username,
            LoginIdentitySpecified: request.LoginIdentitySpecified), ct))
            .ToActionResult();

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteUserCommand(id, User.GetUserId()), ct)).ToActionResult();

    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UsersWorkbookImport.MaxFileBytes + 65536)]
    [ProducesResponseType(typeof(Common.ServiceResult<UsersImportResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Common.ServiceResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Import([FromForm] ImportUsersRequest request, CancellationToken ct)
        => (await UsersWorkbookImport.RunAsync(request.File, User.GetUserId(), scopeFactory, ct)).ToActionResult();
}

/// <summary>Excel workbook containing the users to create or update.</summary>
public sealed record ImportUsersRequest(IFormFile File);

public record CreateUserRequest(string? Email, string Password, string FullName, string Role, string? Phone,
    bool? IsForeignNational = null, string? Username = null);
// Preserve the legacy JSON names, but track explicit null separately from omission.
public sealed class UpdateUserRequest
{
    private string? _fullName, _email, _phone;
    private bool? _isActive, _isForeignNational;
    private string? _username;
    public bool? IsForeignNational { get => _isForeignNational; init { _isForeignNational = value; LoginIdentitySpecified = true; } }
    public string? Username { get => _username; init { _username = value; LoginIdentitySpecified = true; } }
    [JsonIgnore] public bool LoginIdentitySpecified { get; private set; }
    public string? FullName { get => _fullName; init { _fullName = value; FullNameSpecified = true; } }
    public string? Email { get => _email; init { _email = value; EmailSpecified = true; } }
    public string? Phone { get => _phone; init { _phone = value; PhoneSpecified = true; } }
    public bool? IsActive { get => _isActive; init { _isActive = value; IsActiveSpecified = true; } }
    public string? Role { get; init; }
    public string? NewPassword { get; init; }
    [JsonIgnore] public bool FullNameSpecified { get; private set; }
    [JsonIgnore] public bool EmailSpecified { get; private set; }
    [JsonIgnore] public bool PhoneSpecified { get; private set; }
    [JsonIgnore] public bool IsActiveSpecified { get; private set; }
}
