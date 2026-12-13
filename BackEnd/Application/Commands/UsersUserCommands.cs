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
    string FullName,
    string Role,
    string? Phone,
    int? CurrentUserId,
    bool? IsForeignNational = null,
    string? Username = null) : IRequest<ServiceResult<UserDto>>;

public record UpdateUserCommand(
    int Id,
    string? FullName,
    string? Phone,
    string? Role,
    bool? IsActive,
    string? NewPassword,
    int? CurrentUserId,
    bool KeepEmptyProfileFields = false,
    string? Email = null,
    bool EmailSpecified = false,
    bool PhoneSpecified = false,
    bool FullNameSpecified = false,
    bool IsActiveSpecified = false,
    bool? IsForeignNational = null,
    string? Username = null,
    bool LoginIdentitySpecified = false) : IRequest<ServiceResult<UserDto>>;

public record DeleteUserCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

