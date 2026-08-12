using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LanguageInstitute.Application.Features.Identity;

public record RegisterStudentCommand(string Email, string Password, string FullName, string? Phone)
    : IRequest<ServiceResult<AuthTokensDto>>;

public class RegisterStudentCommandValidator : AbstractValidator<RegisterStudentCommand>
{
    public RegisterStudentCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
    }
}

public class RegisterStudentCommandHandler(
    IAppDbContext db,
    IPasswordHasherService passwordHasher,
    IJwtService jwtService) : IRequestHandler<RegisterStudentCommand, ServiceResult<AuthTokensDto>>
{
    public async Task<ServiceResult<AuthTokensDto>> Handle(RegisterStudentCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
            return ServiceResult<AuthTokensDto>.Failed("Email is already registered.");

        var studentRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == RoleNames.Student, cancellationToken);
        if (studentRole is null)
            return ServiceResult<AuthTokensDto>.Failed("Student role is not configured.");

        var user = User.Create(email, "temp", request.FullName, studentRole.Id, request.Phone);
        user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password));
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<AuthTokensDto>.Ok(await TokenHelper.IssueTokensAsync(db, jwtService, user, studentRole.Name, cancellationToken));
    }
}

public record LoginCommand(string Email, string Password) : IRequest<ServiceResult<AuthTokensDto>>;

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class LoginCommandHandler(
    IAppDbContext db,
    IPasswordHasherService passwordHasher,
    IJwtService jwtService) : IRequestHandler<LoginCommand, ServiceResult<AuthTokensDto>>
{
    public async Task<ServiceResult<AuthTokensDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null || !passwordHasher.VerifyPassword(user, user.PasswordHash, request.Password))
            return ServiceResult<AuthTokensDto>.Failed("Invalid email or password.");

        if (!user.IsActive)
            return ServiceResult<AuthTokensDto>.Failed("User account is inactive.");

        return ServiceResult<AuthTokensDto>.Ok(
            await TokenHelper.IssueTokensAsync(db, jwtService, user, user.Role.Name, cancellationToken));
    }
}

public record RefreshTokenCommand(string RefreshToken) : IRequest<ServiceResult<AuthTokensDto>>;

public class RefreshTokenCommandHandler(
    IAppDbContext db,
    IJwtService jwtService) : IRequestHandler<RefreshTokenCommand, ServiceResult<AuthTokensDto>>
{
    public async Task<ServiceResult<AuthTokensDto>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var existing = await db.RefreshTokens
            .Include(t => t.User).ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(t => t.Token == request.RefreshToken, cancellationToken);

        if (existing is null || !existing.IsUsable())
            return ServiceResult<AuthTokensDto>.Failed("Invalid refresh token.");

        var tokens = await TokenHelper.IssueTokensAsync(
            db, jwtService, existing.User, existing.User.Role.Name, cancellationToken, existing);

        return ServiceResult<AuthTokensDto>.Ok(tokens);
    }
}

public record GetMeQuery(int UserId) : IRequest<ServiceResult<UserDto>>;

public class GetMeQueryHandler(IAppDbContext db) : IRequestHandler<GetMeQuery, ServiceResult<UserDto>>
{
    public async Task<ServiceResult<UserDto>> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user is null)
            return ServiceResult<UserDto>.Failed("User not found.");

        return ServiceResult<UserDto>.Ok(new UserDto(
            user.Id, user.Email, user.FullName, user.Phone, user.Role.Name, user.IsActive));
    }
}

internal static class TokenHelper
{
    public static async Task<AuthTokensDto> IssueTokensAsync(
        IAppDbContext db,
        IJwtService jwtService,
        User user,
        string roleName,
        CancellationToken cancellationToken,
        RefreshToken? previous = null)
    {
        var expiresAt = DateTime.UtcNow.AddHours(1);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new("email", user.Email),
            new(ClaimTypes.Role, roleName),
            new("role", roleName),
            new(ClaimTypes.Name, user.FullName),
            new("name", user.FullName)
        };

        var accessToken = jwtService.GenerateAccessToken(claims);
        var refreshTokenValue = jwtService.GenerateRefreshToken();
        var refresh = RefreshToken.Create(
            refreshTokenValue,
            DateTime.UtcNow.AddDays(14),
            user.Id);

        if (previous is not null)
            previous.Revoke(refreshTokenValue, user.Id);

        db.RefreshTokens.Add(refresh);
        await db.SaveChangesAsync(cancellationToken);

        return new AuthTokensDto(accessToken, refreshTokenValue, expiresAt);
    }
}

file static class JwtRegisteredClaimNames
{
    public const string Sub = "sub";
}
