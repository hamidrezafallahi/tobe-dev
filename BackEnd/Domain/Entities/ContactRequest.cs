using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Public site — a message left on the «تماس با ما» form (a question, a consultation or a call-back request).
/// Anonymous; staff call back, write a note and mark it reviewed.
/// </summary>
public class ContactRequest : BaseEntity
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 100;
    public const int PhoneMaxLength = 20;
    public const int EmailMaxLength = 200;
    public const int AddressMaxLength = 500;
    public const int PreferredContactTimeMaxLength = 200;
    public const int MessageMaxLength = 2000;
    public const int AdminNoteMaxLength = 1000;

    private ContactRequest() { }

    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;

    /// <summary>Iranian mobiles retain the legacy local form; other contacts use E.164.</summary>
    public string PhoneNumber { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    /// <summary>City or address, free text.</summary>
    public string? Address { get; private set; }

    /// <summary>A good time to call, free text (for example «شنبه تا چهارشنبه ۱۰ تا ۱۳»).</summary>
    public string? PreferredContactTime { get; private set; }

    public string? Message { get; private set; }

    /// <summary>Staff have called back or answered.</summary>
    public bool IsReviewed { get; private set; }

    public string? AdminNote { get; private set; }

    public string FullName => $"{FirstName} {LastName}";

    public static ContactRequest Create(
        string firstName,
        string lastName,
        string phoneNumber,
        string? email,
        string? address,
        string? preferredContactTime,
        string? message,
        int? currentUserId)
    {
        var request = new ContactRequest
        {
            FirstName = Name(firstName, "First name"),
            LastName = Name(lastName, "Last name"),
            PhoneNumber = Phone(phoneNumber),
            Email = NormalizeEmail(email),
            Address = Optional(address, AddressMaxLength, "Address"),
            PreferredContactTime = Optional(preferredContactTime, PreferredContactTimeMaxLength, "Preferred contact time"),
            Message = Optional(message, MessageMaxLength, "Message"),
            IsReviewed = false
        };
        request.MarkCreated(currentUserId);
        return request;
    }

    /// <summary>Staff corrections. Null keeps a value; an empty string clears an optional one.</summary>
    public void Update(
        string? firstName,
        string? lastName,
        string? phoneNumber,
        string? email,
        string? address,
        string? preferredContactTime,
        string? message,
        int currentUserId)
    {
        if (!string.IsNullOrWhiteSpace(firstName)) FirstName = Name(firstName, "First name");
        if (!string.IsNullOrWhiteSpace(lastName)) LastName = Name(lastName, "Last name");
        if (!string.IsNullOrWhiteSpace(phoneNumber)) PhoneNumber = Phone(phoneNumber);
        if (email != null) Email = NormalizeEmail(email);
        if (address != null) Address = Optional(address, AddressMaxLength, "Address");
        if (preferredContactTime != null) PreferredContactTime = Optional(preferredContactTime, PreferredContactTimeMaxLength, "Preferred contact time");
        if (message != null) Message = Optional(message, MessageMaxLength, "Message");
        MarkUpdated(currentUserId);
    }

    /// <summary>Reviewed flag and staff note. A null note keeps the current one.</summary>
    public void SetReview(bool isReviewed, string? adminNote, int? currentUserId)
    {
        IsReviewed = isReviewed;
        if (adminNote != null)
            AdminNote = Optional(adminNote, AdminNoteMaxLength, "Note");
        MarkUpdated(currentUserId);
    }

    private static string Name(string? value, string field)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length < NameMinLength || trimmed.Length > NameMaxLength)
            throw new DomainException($"{field} must be between {NameMinLength} and {NameMaxLength} characters.");
        return trimmed;
    }

    private static string Phone(string? value)
    {
        try
        {
            return PlacementRequest.NormalizeContactPhone(value);
        }
        catch (DomainException)
        {
            throw new DomainException("Mobile number is invalid.");
        }
    }

    private static string? NormalizeEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        var at = trimmed.IndexOf('@');
        var valid = trimmed.Length <= EmailMaxLength
            && at > 0
            && at == trimmed.LastIndexOf('@')
            && trimmed.IndexOf('.', at) > at + 1
            && !trimmed.EndsWith('.')
            && !trimmed.Any(char.IsWhiteSpace);
        if (!valid)
            throw new DomainException("Email is invalid.");
        return trimmed.ToLowerInvariant();
    }

    private static string? Optional(string? value, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"{field} must be at most {max} characters.");
        return trimmed;
    }
}
