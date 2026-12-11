using Common;
using FluentValidation;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Identity;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LanguageInstitute.Application.Features.Identity;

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
    IUnitOfWork db,
    IPasswordHasherService passwordHasher,
    IJwtService jwtService,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
    IUserManagementWriteScope writes) : IRequestHandler<RegisterStudentCommand, ServiceResult<AuthTokensDto>>
{
    public async Task<ServiceResult<AuthTokensDto>> Handle(RegisterStudentCommand request, CancellationToken cancellationToken)
    {
        const string rejected = "Registration could not be completed.";
        var email = IdentityNormalizer.Email(request.Email);
        var phone = IdentityNormalizer.Phone(request.Phone);
        if (email.State != IdentityValueState.Valid || IdentityReservation.IsInternalEmail(email.Canonical!)
            || phone.State == IdentityValueState.Invalid)
            return ServiceResult<AuthTokensDto>.Failed(rejected);

        // Serialize with admin creation and management writes before checking all account states.
        await using var tx = await writes.BeginAsync(cancellationToken);
        var conflict = await IdentityReservation.CheckAsync(db, email.Canonical!, phone.Canonical, null, cancellationToken);
        if (conflict == IdentityConflict.CapacityExceeded)
            return ServiceResult<AuthTokensDto>.Failed("Registration is temporarily unavailable.", 503);
        if (conflict != IdentityConflict.None)
            return ServiceResult<AuthTokensDto>.Failed(rejected);

        var studentRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == RoleNames.Student, cancellationToken);
        if (studentRole is null)
            return ServiceResult<AuthTokensDto>.Failed("Student role is not configured.");

        var user = User.Create(email.Canonical!, "temp", request.FullName, studentRole.Id, phone.Canonical);
        user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password));
        db.Users.Add(user);
        AuthTokensDto tokens;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            tokens = await TokenHelper.IssueTokensAsync(db, jwtService, user, studentRole.Name, cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Public response does not name the conflicting field/account. Dispose rolls back.
            return ServiceResult<AuthTokensDto>.Failed(rejected);
        }
        await tx.DisposeAsync();
        await notifier.StudentRegisteredAsync(user);
        return ServiceResult<AuthTokensDto>.Ok(tokens);
    }
}

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class LoginCommandHandler(
    IUnitOfWork db,
    IPasswordHasherService passwordHasher,
    IJwtService jwtService) : IRequestHandler<LoginCommand, ServiceResult<AuthTokensDto>>
{
    public async Task<ServiceResult<AuthTokensDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null || !passwordHasher.VerifyPassword(user, user.PasswordHash, request.Password))
            return ServiceResult<AuthTokensDto>.Failed("Invalid email or password.", 401);

        if (!user.IsActive)
            return ServiceResult<AuthTokensDto>.Failed("User account is inactive.", 403);

        return ServiceResult<AuthTokensDto>.Ok(
            await TokenHelper.IssueTokensAsync(db, jwtService, user, user.Role.Name, cancellationToken));
    }
}

public class RefreshTokenCommandHandler(
    IUnitOfWork db,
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

public class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8);
    }
}

public class ChangePasswordCommandHandler(
    IUnitOfWork db,
    IPasswordHasherService passwordHasher) : IRequestHandler<ChangePasswordCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<object>.NotFound("User not found.");

        if (!passwordHasher.VerifyPassword(user, user.PasswordHash, request.CurrentPassword))
            return ServiceResult<object>.Failed("Current password is incorrect.", 401);

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
            return ServiceResult<object>.Failed("New password must be different.");

        user.ChangePassword(passwordHasher.HashPassword(user, request.NewPassword), request.UserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { changed = true });
    }
}


