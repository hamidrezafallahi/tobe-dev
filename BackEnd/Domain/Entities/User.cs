using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class User : BaseEntity
{
    private User() { }

    public string? Email { get; private set; }
    // Login names are optional; shared contacts never identify ownership.
    public string? Username { get; private set; }
    public bool IsForeignNational { get; private set; }
    public string PasswordHash { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string FullName => $"{FirstName} {LastName}";
    public string Phone { get; private set; } = string.Empty;
    public int RoleId { get; private set; }
    public Role Role { get; private set; } = null!;
    public bool MustChangePassword { get; private set; }

    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    public static User Create(
        string? email,
        string passwordHash,
        string firstName,
        string lastName,
        int roleId,
        string phone,
        int? currentUserId = null,
        string? username = null,
        bool isForeignNational = false)
    {
        ValidatePhone(phone);
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");
        ValidateName(firstName, lastName);
        if (roleId <= 0)
            throw new DomainException("Role is required.");

        var user = new User
        {
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Phone = phone.Trim(),
            RoleId = roleId
        };
        user.MarkCreated(currentUserId);
        user.SetLoginIdentity(isForeignNational, username, currentUserId);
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

    public void Rename(string firstName, string lastName, int? currentUserId = null)
    {
        ValidateName(firstName, lastName);
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        MarkUpdated(currentUserId);
    }

    private static void ValidateName(string firstName, string lastName)
    {
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) ||
            firstName.Trim().Length > 100 || lastName.Trim().Length > 100)
            throw new DomainException("First name and last name are required (maximum 100 characters each).");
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
        ValidatePhone(phone);
        Phone = phone!.Trim();
        MarkUpdated(actorId);
    }

    private static void ValidatePhone(string? phone)
    {
        // The application validates country-specific numbering with libphonenumber.
        if (phone is null || !System.Text.RegularExpressions.Regex.IsMatch(phone.Trim(), @"^\+[1-9][0-9]{6,14}$"))
            throw new DomainException("Use a valid international phone number.");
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
