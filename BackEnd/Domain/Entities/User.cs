using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class User : BaseEntity
{
    private User() { }

    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string? Phone { get; private set; }
    public int RoleId { get; private set; }
    public Role Role { get; private set; } = null!;
    public bool MustChangePassword { get; private set; }

    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    public static User Create(
        string email,
        string passwordHash,
        string fullName,
        int roleId,
        string? phone = null,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainException("Email is required.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("Full name is required.");
        if (roleId <= 0)
            throw new DomainException("Role is required.");

        var user = new User
        {
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            FullName = fullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            RoleId = roleId
        };
        user.MarkCreated(currentUserId);
        return user;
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

    // Only the verified identity workflow may call these methods; no generic profile mutation.
    public void ApplyVerifiedEmail(string email, int actorId)
    {
        if (string.IsNullOrWhiteSpace(email)) throw new DomainException("Email is required.");
        Email = email;
        MarkUpdated(actorId);
    }

    public void ApplyVerifiedPhone(string phone, int actorId)
    {
        if (string.IsNullOrWhiteSpace(phone)) throw new DomainException("Phone is required.");
        Phone = phone;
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
