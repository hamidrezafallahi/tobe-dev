using System.Text;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Public site — a visitor asks for a level assessment (تعیین سطح). Anonymous; Staff follow up by phone.
/// Different from <see cref="PlacementAttempt"/> (the online CEFR test taken by a logged-in student).
/// </summary>
public class PlacementRequest : BaseEntity
{
    public const int NameMaxLength = 80;
    public const int LanguageMaxLength = 60;
    public const int LevelMaxLength = 60;
    public const int PreferredTimeMaxLength = 120;
    public const int NotesMaxLength = 1000;
    public const int StaffNoteMaxLength = 1000;
    public const int EmailMaxLength = 200;
    public const int SmsErrorMaxLength = 500;

    private PlacementRequest() { }

    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    /// <summary>Iranian mobiles retain the legacy local form; other contacts use E.164.</summary>
    public string Phone { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public int Age { get; private set; }
    public string Language { get; private set; } = string.Empty;
    /// <summary>Self-assessed level (free text or CEFR), optional.</summary>
    public string? CurrentLevel { get; private set; }
    public TeachingModes PreferredMode { get; private set; }
    public string? PreferredTime { get; private set; }
    public string? Notes { get; private set; }

    public PlacementRequestStatus Status { get; private set; } = PlacementRequestStatus.New;
    public string? StaffNote { get; private set; }
    public SmsNotifyStatus SmsStatus { get; private set; } = SmsNotifyStatus.NotSent;
    public string? SmsError { get; private set; }
    /// <summary>Set when the visitor asked from a course page for one specific open class.</summary>
    public int? RequestedClassId { get; private set; }

    public string FullName => $"{FirstName} {LastName}";

    public static PlacementRequest Create(
        string firstName,
        string lastName,
        string phone,
        int age,
        string language,
        string? currentLevel,
        TeachingModes preferredMode,
        string? preferredTime,
        string? notes,
        string? email = null)
    {
        var request = new PlacementRequest
        {
            FirstName = Required(firstName, NameMaxLength, "First name"),
            LastName = Required(lastName, NameMaxLength, "Last name"),
            Phone = NormalizeContactPhone(phone),
            Age = age is >= 4 and <= 100 ? age : throw new DomainException("Age must be between 4 and 100."),
            Language = Required(language, LanguageMaxLength, "Language"),
            CurrentLevel = TeacherProfile.Limit(currentLevel, LevelMaxLength, "Current level"),
            PreferredMode = preferredMode is TeachingModes.None or TeachingModes.Online or TeachingModes.Private
                or TeachingModes.SemiPrivate or TeachingModes.Group or TeachingModes.InPerson
                ? preferredMode
                : throw new DomainException("Preferred class type is invalid."),
            PreferredTime = TeacherProfile.Limit(preferredTime, PreferredTimeMaxLength, "Preferred time"),
            Notes = TeacherProfile.Limit(notes, NotesMaxLength, "Notes"),
            Email = NormalizeEmail(email)
        };
        request.MarkCreated();
        return request;
    }

    public void SetRequestedClass(int? classId)
    {
        RequestedClassId = classId is > 0 ? classId : null;
    }

    public void ChangeStatus(PlacementRequestStatus status, string? staffNote, int currentUserId)
    {
        if (!Enum.IsDefined(status))
            throw new DomainException("Status is invalid.");
        Status = status;
        StaffNote = TeacherProfile.Limit(staffNote, StaffNoteMaxLength, "Staff note");
        MarkUpdated(currentUserId);
    }

    public void RecordSms(SmsNotifyStatus status, string? error = null)
    {
        SmsStatus = status;
        SmsError = string.IsNullOrWhiteSpace(error)
            ? null
            : error.Length > SmsErrorMaxLength ? error[..SmsErrorMaxLength] : error;
    }

    // Application handlers perform full numbering-plan validation before calling the domain.
    // Domain accepts only canonical international syntax or the existing Iranian mobile format.
    public static string NormalizeContactPhone(string? raw)
    {
        if (raw is { Length: >= 3 and <= 16 } && raw[0] == '+' &&
            raw[1] is >= '1' and <= '9' && raw[1..].All(char.IsAsciiDigit))
            return raw;
        return NormalizeIranMobile(raw);
    }

    /// <summary>Accepts 09xxxxxxxxx, +989xxxxxxxxx, 00989…, 9xxxxxxxxx, with Persian/Arabic digits and separators.</summary>
    public static string NormalizeIranMobile(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new DomainException("Mobile number is required.");

        var digits = new StringBuilder();
        foreach (var ch in raw)
        {
            if (ch is >= '0' and <= '9') digits.Append(ch);
            else if (ch is >= '۰' and <= '۹') digits.Append((char)('0' + (ch - '۰')));
            else if (ch is >= '٠' and <= '٩') digits.Append((char)('0' + (ch - '٠')));
            else if (ch is ' ' or '-' or '(' or ')' or '+' or '‌') continue;
            else throw new DomainException("Mobile number is invalid.");
        }

        var value = digits.ToString();
        if (value.StartsWith("0098", StringComparison.Ordinal)) value = "0" + value[4..];
        else if (value.StartsWith("98", StringComparison.Ordinal) && value.Length == 12) value = "0" + value[2..];
        else if (value.StartsWith('9') && value.Length == 10) value = "0" + value;

        if (value.Length != 11 || !value.StartsWith("09", StringComparison.Ordinal))
            throw new DomainException("Mobile number must look like 09xxxxxxxxx.");
        return value;
    }

    private static string? NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;
        var trimmed = email.Trim();
        if (trimmed.Length > EmailMaxLength || !trimmed.Contains('@') || trimmed.StartsWith('@') || trimmed.EndsWith('@'))
            throw new DomainException("Email is invalid.");
        return trimmed.ToLowerInvariant();
    }

    private static string Required(string? value, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{field} is required.");
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"{field} must be at most {max} characters.");
        return trimmed;
    }
}
