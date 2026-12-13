using Common;
using LanguageInstitute.Application.Common.Identity;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LanguageInstitute.Application.Features.Identity;

internal static class TokenHelper
{
    public static async Task<AuthTokensDto> IssueTokensAsync(
        IUnitOfWork db,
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
            // Primary role first — GetRole() / FE login payload stay "Developer".
            new(ClaimTypes.Role, roleName),
            new("role", roleName),
            new(ClaimTypes.Name, user.FullName),
            new("name", user.FullName)
        };

        // No fabricated email and no national-code/username claim.
        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            claims.Add(new Claim(ClaimTypes.Email, user.Email));
            claims.Add(new Claim("email", user.Email));
        }

        // Developer is ops superuser: satisfy Teacher/Staff/Director [Authorize(Roles=…)] checks.
        if (roleName.Equals(RoleNames.Developer, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var elevated in RoleNames.DeveloperElevatedRoles)
                claims.Add(new Claim(ClaimTypes.Role, elevated));
        }

        var refreshTokenValue = jwtService.GenerateRefreshToken();
        var refresh = RefreshToken.Create(
            RefreshSecrets.Digest(refreshTokenValue),
            DateTime.UtcNow.AddDays(14),
            user.Id);

        if (previous is not null)
            previous.Revoke(RefreshSecrets.Digest(refreshTokenValue), user.Id);

        db.RefreshTokens.Add(refresh);
        await db.SaveChangesAsync(cancellationToken);

        claims.Add(new Claim("tobe_session_id", refresh.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var accessToken = jwtService.GenerateAccessToken(claims);
        return new AuthTokensDto(accessToken, refreshTokenValue, expiresAt, user.MustChangePassword);
    }
}

file static class JwtRegisteredClaimNames
{
    public const string Sub = "sub";
}


