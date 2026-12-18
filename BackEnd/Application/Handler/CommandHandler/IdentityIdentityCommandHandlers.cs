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
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(256);
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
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
        var phone = IdentityNormalizer.Phone(request.Phone, request.PhoneCountryCode);
        if (email.State == IdentityValueState.Invalid || IdentityReservation.IsInternalEmail(email.Canonical)
            || phone.State != IdentityValueState.Valid || phone.Canonical is not string canonicalPhone)
            return ServiceResult<AuthTokensDto>.Failed(rejected);

        // Serialize with admin creation and management writes; deleted accounts do not reserve identities.
        await using var tx = await writes.BeginAsync(cancellationToken);
        // Nationality is required; the supplied username is optional and unique when present.
        if (request.IsForeignNational is not bool foreign) return ServiceResult<AuthTokensDto>.Failed(rejected);
        var identity = LoginNamePolicy.Username(request.Username, foreign);
        if (identity.State == IdentityValueState.Invalid) return ServiceResult<AuthTokensDto>.Failed(rejected);
        var username = identity.Canonical;
        if (username is not null && await LoginNamePolicy.IsTakenAsync(db, username, null, cancellationToken))
            return ServiceResult<AuthTokensDto>.Failed(rejected);
        var studentRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == RoleNames.Student, cancellationToken);
        if (studentRole is null)
            return ServiceResult<AuthTokensDto>.Failed("Student role is not configured.");

        var user = User.Create(email.Canonical, "temp", request.FirstName, request.LastName, studentRole.Id, canonicalPhone,
            username: username, isForeignNational: foreign);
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
        const string invalid = "Invalid credentials. Use your unique username if the contact is shared.";
        await using var tx = await writes.BeginAsync(cancellationToken);
        var identifier = request.Identifier.Trim();
        var username = LoginNamePolicy.Normalize(identifier);
        var email = IdentityNormalizer.Email(identifier);
        var phone = IdentityNormalizer.Phone(identifier);
        var attemptIdentifier = phone.State == IdentityValueState.Valid ? phone.Canonical!
            : email.State == IdentityValueState.Valid ? email.Canonical! : username;
        var identifierKey = attempts.Key(null, attemptIdentifier);
        if (!attempts.TryAttempt(identifierKey))
            return ServiceResult<AuthTokensDto>.Failed("Try again later.", 429);

        // Union all identifier interpretations before checking passwords; never choose the first account.
        // Bound both the database result and expensive password verification, failing closed on overflow.
        const int maxCandidates = 8;
        var candidates = await db.Users.Include(u => u.Role)
            .Where(u => !u.IsDeleted && u.IsActive && u.Role.IsActive && !u.Role.IsDeleted &&
                (u.Username == username ||
                 (email.Canonical != null && u.Email == email.Canonical) ||
                 (phone.Canonical != null && u.Phone == phone.Canonical)))
            .OrderBy(u => u.Id).Take(maxCandidates + 1).ToListAsync(cancellationToken);
        if (candidates.Count == 0 || candidates.Count > maxCandidates)
        {
            attempts.Verify(passwordHasher, null, request.Password);
            return ServiceResult<AuthTokensDto>.Failed(invalid, 401);
        }

        User? user = null;
        var matches = 0;
        var blocked = false;
        foreach (var candidate in candidates)
        {
            if (RoleNames.IsGuest(candidate.Role.Name)) continue;
            // Every alias shares the account's existing failure budget.
            if (!attempts.TryAttempt(attempts.Key(candidate.Id, attemptIdentifier)))
            {
                blocked = true;
                continue;
            }
            if (attempts.Verify(passwordHasher, candidate, request.Password))
            {
                user = candidate;
                matches++;
            }
        }
        // A locked candidate might also match: do not infer uniqueness by excluding it.
        if (blocked || matches != 1 || user is null)
            return ServiceResult<AuthTokensDto>.Failed(invalid, 401);

        attempts.Succeeded(identifierKey);
        attempts.Succeeded(attempts.Key(user.Id, attemptIdentifier));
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
