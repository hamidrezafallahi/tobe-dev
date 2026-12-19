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
            request.Email, request.Password, request.FirstName, request.LastName, request.Role, request.Phone, User.GetUserId(), request.IsForeignNational, request.Username, request.PhoneCountryCode), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateUserRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateUserCommand(
            id, request.FirstName, request.LastName, request.Phone, request.Role, request.IsActive, request.NewPassword, User.GetUserId(),
            Email: request.Email, EmailSpecified: request.EmailSpecified, PhoneSpecified: request.PhoneSpecified,
            FirstNameSpecified: request.FirstNameSpecified, LastNameSpecified: request.LastNameSpecified, IsActiveSpecified: request.IsActiveSpecified,
            IsForeignNational: request.IsForeignNational, Username: request.Username,
            LoginIdentitySpecified: request.LoginIdentitySpecified, PhoneCountryCode: request.PhoneCountryCode), ct))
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

public record CreateUserRequest(string? Email, string Password, string FirstName, string LastName, string Role, string? Phone,
    bool? IsForeignNational = null, string? Username = null, string? PhoneCountryCode = null);
// Track explicit null separately from omitted profile fields.
public sealed class UpdateUserRequest
{
    private string? _firstName, _lastName, _email, _phone;
    private bool? _isActive, _isForeignNational;
    private string? _username;
    public bool? IsForeignNational { get => _isForeignNational; init { _isForeignNational = value; LoginIdentitySpecified = true; } }
    public string? Username { get => _username; init { _username = value; LoginIdentitySpecified = true; } }
    [JsonIgnore] public bool LoginIdentitySpecified { get; private set; }
    public string? FirstName { get => _firstName; init { _firstName = value; FirstNameSpecified = true; } }
    public string? LastName { get => _lastName; init { _lastName = value; LastNameSpecified = true; } }
    public string? Email { get => _email; init { _email = value; EmailSpecified = true; } }
    public string? Phone { get => _phone; init { _phone = value; PhoneSpecified = true; } }
    public bool? IsActive { get => _isActive; init { _isActive = value; IsActiveSpecified = true; } }
    public string? Role { get; init; }
    public string? NewPassword { get; init; }
    public string? PhoneCountryCode { get; init; }
    [JsonIgnore] public bool FirstNameSpecified { get; private set; }
    [JsonIgnore] public bool LastNameSpecified { get; private set; }
    [JsonIgnore] public bool EmailSpecified { get; private set; }
    [JsonIgnore] public bool PhoneSpecified { get; private set; }
    [JsonIgnore] public bool IsActiveSpecified { get; private set; }
}
