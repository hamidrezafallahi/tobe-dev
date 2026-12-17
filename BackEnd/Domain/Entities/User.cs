using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class User : BaseEntity
{
    private User() { }

    public string? Email { get; private set; }
    // Null represents an existing/system account whose identity has not been supplied.
    public string? Username { get; private set; }
    public bool? IsForeignNational { get; private set; }
    public string PasswordHash { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string? Phone { get; private set; }
    public int RoleId { get; private set; }
    public Role Role { get; private set; } = null!;
    public bool MustChangePassword { get; private set; }

    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    public static User Create(
        string? email,
        string passwordHash,
        string fullName,
        int roleId,
        string? phone = null,
        int? currentUserId = null,
        string? username = null,
        bool? isForeignNational = null)
    {
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(username) && string.IsNullOrWhiteSpace(phone))
            throw new DomainException("A login identifier is required.");
        if (username is not null && isForeignNational is null)
            throw new DomainException("Choose nationality.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("Full name is required.");
        if (roleId <= 0)
            throw new DomainException("Role is required.");

        var user = new User
        {
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            FullName = fullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            RoleId = roleId
        };
        user.MarkCreated(currentUserId);
        if (isForeignNational is bool foreign) user.SetLoginIdentity(foreign, username, currentUserId);
        return user;
    }

    // Call only after application-level username/national-code validation.
    public void SetLoginIdentity(bool isForeignNational, string? username, int? actorId = null)
    {
        if (username is not null && (string.IsNullOrWhiteSpace(username) || username.Length > 64))
            throw new DomainException("Invalid username.");
        Username = username;
        IsForeignNational = isForeignNational;
        MarkUpdated(actorId);
    }

    public void SoftDelete(int? actorId)
    {
        MarkDeleted(actorId);
        SetActive(false,actorId);
    }

    public void RestoreInactive(int? actorId) => RestoreDeleted(actorId);

    public void Rename(string fullName, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("Full name is required.");

        FullName = fullName.Trim();
        MarkUpdated(currentUserId);
    }

    // Called by authorized account-management application commands after validation.
    public void ChangeEmail(string? email, int? actorId = null)
    {
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(Username) && string.IsNullOrWhiteSpace(Phone))
            throw new DomainException("A login identifier is required.");
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        MarkUpdated(actorId);
    }

    public void ChangePhone(string? phone, int? actorId = null)
    {
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        MarkUpdated(actorId);
    }

    public void SetPasswordHash(string passwordHash, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");
        PasswordHash = passwordHash;
        MarkUpdated(currentUserId);
    }

    public void SetMustChangePassword(bool value, int? currentUserId = null)
    {
        MustChangePassword = value;
        MarkUpdated(currentUserId);
    }

    public void ChangePassword(string passwordHash, int? currentUserId = null)
    {
        SetPasswordHash(passwordHash, currentUserId);
        MustChangePassword = false;
    }

    public void ChangeRole(int roleId, int? currentUserId = null)
    {
        if (roleId <= 0)
            throw new DomainException("Role is required.");
        RoleId = roleId;
        MarkUpdated(currentUserId);
    }
}
