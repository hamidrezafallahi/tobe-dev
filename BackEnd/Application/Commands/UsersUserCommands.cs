using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Users;

public record CreateUserCommand(
    string? Email,
    string Password,
    string FirstName, string LastName,
    string Role,
    string? Phone,
    int? CurrentUserId,
    bool? IsForeignNational = null,
    string? Username = null, string? PhoneCountryCode = null) : IRequest<ServiceResult<UserDto>>;

public record UpdateUserCommand(
    int Id,
    string? FirstName, string? LastName,
    string? Phone,
    string? Role,
    bool? IsActive,
    string? NewPassword,
    int? CurrentUserId,
    bool KeepEmptyProfileFields = false,
    string? Email = null,
    bool EmailSpecified = false,
    bool PhoneSpecified = false,
    bool FirstNameSpecified = false, bool LastNameSpecified = false,
    bool IsActiveSpecified = false,
    bool? IsForeignNational = null,
    string? Username = null,
    bool LoginIdentitySpecified = false, string? PhoneCountryCode = null) : IRequest<ServiceResult<UserDto>>;

public record DeleteUserCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

