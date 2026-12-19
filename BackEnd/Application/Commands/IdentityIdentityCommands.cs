using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LanguageInstitute.Application.Features.Identity;

public record RegisterStudentCommand(string? Email, string Password, string FirstName, string LastName, string? Phone,
    bool? IsForeignNational = null, string? Username = null, string? PhoneCountryCode = null)
    : IRequest<ServiceResult<AuthTokensDto>>;

public record LoginCommand(string Identifier, string Password) : IRequest<ServiceResult<AuthTokensDto>>;

public record RefreshTokenCommand(string RefreshToken) : IRequest<ServiceResult<AuthTokensDto>>;

public record ChangePasswordCommand(int UserId, string CurrentPassword, string NewPassword)
    : IRequest<ServiceResult<object>>;


public record LogoutCommand(int UserId,int SessionId) : IRequest<ServiceResult<object>>;

public sealed class LogoutRefreshCommand(string refreshToken) : IRequest<ServiceResult<object>>
{
    public string RefreshToken { get; }=refreshToken;
}
