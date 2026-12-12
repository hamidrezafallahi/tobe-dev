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
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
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
        if (email.State == IdentityValueState.Invalid || IdentityReservation.IsInternalEmail(email.Canonical)
            || phone.State == IdentityValueState.Invalid)
            return ServiceResult<AuthTokensDto>.Failed(rejected);

        // Serialize with admin creation and management writes; deleted accounts do not reserve identities.
        await using var tx = await writes.BeginAsync(cancellationToken);
        string? username = null;
        if (request.IsForeignNational is not null || request.Username is not null)
        {
            if (request.IsForeignNational is not bool foreign) return ServiceResult<AuthTokensDto>.Failed(rejected);
            var identity = LoginNamePolicy.Username(request.Username, foreign);
            if (identity.State != IdentityValueState.Valid) return ServiceResult<AuthTokensDto>.Failed(rejected);
            username = identity.Canonical!;
            if (await LoginNamePolicy.IsTakenAsync(db, username, null, cancellationToken))
                return ServiceResult<AuthTokensDto>.Failed(rejected);
        }
        if (email.State == IdentityValueState.Missing && username is null)
            return ServiceResult<AuthTokensDto>.Failed(rejected);
        var conflict = await IdentityReservation.CheckAsync(db, email.Canonical, null, null, cancellationToken);
        if (conflict == IdentityConflict.CapacityExceeded)
            return ServiceResult<AuthTokensDto>.Failed("Registration is temporarily unavailable.", 503);
        if (conflict != IdentityConflict.None)
            return ServiceResult<AuthTokensDto>.Failed(rejected);

        var studentRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == RoleNames.Student, cancellationToken);
        if (studentRole is null)
            return ServiceResult<AuthTokensDto>.Failed("Student role is not configured.");

        var user = User.Create(email.Canonical, "temp", request.FullName, studentRole.Id, phone.Canonical,
            username: username, isForeignNational: request.IsForeignNational);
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
        RuleFor(x => x.Identifier).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

public class LoginCommandHandler(
    IUnitOfWork db,
    IPasswordHasherService passwordHasher,
    IJwtService jwtService,
    IUserManagementWriteScope writes,
    LoginAttemptGate attempts) : IRequestHandler<LoginCommand, ServiceResult<AuthTokensDto>>
{
    public async Task<ServiceResult<AuthTokensDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        const string invalid = "Invalid email or password.";
        await using var tx = await writes.BeginAsync(cancellationToken);
        var identifier = request.Identifier.Trim();
        string attemptIdentifier=LoginNamePolicy.Normalize(identifier);
        User? user = null;
        if (identifier.Contains('@'))
        {
            // Existing email login remains compatible with legacy accounts.
            var email = identifier.ToLowerInvariant();
            user = await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
        }
        else
        {
            var username = attemptIdentifier;
            user = await db.Users.Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Username == username, cancellationToken);
            var phone = IdentityNormalizer.Phone(identifier);
            if (phone.State == IdentityValueState.Valid)
            {
                var candidate = await db.Users.Include(u => u.Role)
                    .FirstOrDefaultAsync(u => u.Phone == phone.Canonical, cancellationToken);
                if (candidate is not null)
                {
                    // An identifier that resolves to different accounts must never select either account.
                    bool uniquePhone = await IdentityReservation.CheckAsync(db, null, phone.Canonical, candidate.Id, cancellationToken) == IdentityConflict.None;
                    if (!uniquePhone || (user is not null && user.Id != candidate.Id))
                        user = null;
                    else
                        user = candidate;
                }
                if (user is null) attemptIdentifier = phone.Canonical!;
            }
        }

        var attemptKey=attempts.Key(user?.Id,attemptIdentifier);
        if(!attempts.TryAttempt(attemptKey))
            return ServiceResult<AuthTokensDto>.Failed("Try again later.",429);
        var correct=attempts.Verify(passwordHasher,user,request.Password);
        if (!correct || user is null || !user.IsActive || user.IsDeleted || !user.Role.IsActive
            || user.Role.IsDeleted || RoleNames.IsGuest(user.Role.Name))
            return ServiceResult<AuthTokensDto>.Failed(invalid, 401);

        attempts.Succeeded(attemptKey);
        var tokens = await TokenHelper.IssueTokensAsync(db, jwtService, user, user.Role.Name, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<AuthTokensDto>.Ok(tokens);
    }
}

public class RefreshTokenCommandHandler(
    IUnitOfWork db,
    IJwtService jwtService,
    IUserManagementWriteScope writes) : IRequestHandler<RefreshTokenCommand, ServiceResult<AuthTokensDto>>
{
    public async Task<ServiceResult<AuthTokensDto>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var existing = await RefreshSecrets.FindAsync(db,request.RefreshToken,cancellationToken);
        if(existing is null || existing.IsDeleted || existing.ExpiryDate<=DateTime.UtcNow)
            return ServiceResult<AuthTokensDto>.Failed("Invalid refresh token.",401);
        if(existing.IsRevoked)
        {
            // A second use of a rotated token is replay; revoke successors, not unrelated sessions.
            if(existing.ReplacedByToken is not null)
            {
                await RefreshSecrets.RevokeChainAsync(db,existing,cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
            }
            return ServiceResult<AuthTokensDto>.Failed("Invalid refresh token.",401);
        }
        var user=await db.Users.Include(u=>u.Role).FirstOrDefaultAsync(u=>u.Id==existing.UserId,cancellationToken);
        if(user is null || !user.IsActive || user.IsDeleted || !user.Role.IsActive || user.Role.IsDeleted)
            return ServiceResult<AuthTokensDto>.Failed("Invalid refresh token.",401);

        var tokens = await TokenHelper.IssueTokensAsync(db, jwtService, user, user.Role.Name, cancellationToken, existing);
        await tx.CommitAsync(cancellationToken);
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
    IPasswordHasherService passwordHasher,
    IUserManagementWriteScope writes) : IRequestHandler<ChangePasswordCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.UserId && u.IsActive && !u.IsDeleted, cancellationToken);
        if (user is null)
            return ServiceResult<object>.NotFound("User not found.");

        if (!passwordHasher.VerifyPassword(user, user.PasswordHash, request.CurrentPassword))
            return ServiceResult<object>.Failed("Current password is incorrect.", 401);

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
            return ServiceResult<object>.Failed("New password must be different.");

        user.ChangePassword(passwordHasher.HashPassword(user, request.NewPassword), request.UserId);
        await IdentitySessions.RevokeAllAsync(db,user.Id,user.Id,cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { changed = true, reauthenticate = true });
    }
}



public class LogoutCommandHandler(IUnitOfWork db,IUserManagementWriteScope writes)
    : IRequestHandler<LogoutCommand,ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(LogoutCommand request,CancellationToken ct)
    {
        await using var tx=await writes.BeginAsync(ct);
        var session=await db.RefreshTokens.FirstOrDefaultAsync(t=>t.Id==request.SessionId && t.UserId==request.UserId,ct);
        if(session is not null && !session.IsRevoked)
        {
            session.Revoke(currentUserId:request.UserId);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return ServiceResult<object>.Ok(new { loggedOut=true });
    }
}

public class LogoutRefreshCommandHandler(IUnitOfWork db,IUserManagementWriteScope writes)
    : IRequestHandler<LogoutRefreshCommand,ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(LogoutRefreshCommand request,CancellationToken ct)
    {
        await using var tx=await writes.BeginAsync(ct);
        var session=await RefreshSecrets.FindAsync(db,request.RefreshToken,ct);
        if(session is not null && !session.IsDeleted && session.ExpiryDate>DateTime.UtcNow)
        {
            await RefreshSecrets.RevokeChainAsync(db,session,ct);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        // Generic response, even for missing/expired credentials.
        return ServiceResult<object>.Ok(new { loggedOut=true });
    }
}
