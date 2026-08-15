using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;
using System.Security.Cryptography;
using System.Text;

namespace LanguageInstitute.Domain.Entities;

/// <summary>P086–P087 / DOMAIN §4.7 — Attendance and Completion certificates (Achievement later).</summary>
public class Certificate : BaseEntity
{
    public const int SerialMaxLength = 40;
    public const int PayloadHashMaxLength = 64;
    public const int PdfPathMaxLength = 260;
    public const int StudentNameMaxLength = 200;
    public const int ClassTitleMaxLength = 200;

    private Certificate() { }

    public int EnrollmentId { get; private set; }
    public ClassEnrollment Enrollment { get; private set; } = null!;
    public CertificateType Type { get; private set; }
    public DateTime IssuedAt { get; private set; }
    public string SerialNumber { get; private set; } = string.Empty;
    public string PayloadHash { get; private set; } = string.Empty;
    public string PdfPath { get; private set; } = string.Empty;
    public int AttendancePercent { get; private set; }
    public int RequiredAttendancePercent { get; private set; }
    public int PresentOrExcusedCount { get; private set; }
    public int OccurrenceCount { get; private set; }
    /// <summary>P087 — final weighted grade at issue time (Completion only).</summary>
    public int? FinalPercent { get; private set; }
    public int? RequiredFinalPercent { get; private set; }
    public string StudentName { get; private set; } = string.Empty;
    public string ClassTitle { get; private set; } = string.Empty;
    public int IssuedByUserId { get; private set; }
    public User IssuedBy { get; private set; } = null!;

    public static Certificate IssueAttendance(
        ClassEnrollment enrollment,
        string serialNumber,
        int attendancePercent,
        int requiredAttendancePercent,
        int presentOrExcusedCount,
        int occurrenceCount,
        string studentName,
        string classTitle,
        int issuedByUserId,
        int? currentUserId = null)
    {
        if (enrollment is null)
            throw new DomainException("Enrollment is required.");
        if (enrollment.Status is not (EnrollmentStatus.Active or EnrollmentStatus.Completed))
            throw new DomainException("Attendance certificate requires an Active or Completed enrollment.");
        if (occurrenceCount <= 0)
            throw new DomainException("At least one session occurrence is required.");
        if (requiredAttendancePercent is < 1 or > 100)
            throw new DomainException("Required attendance percent must be between 1 and 100.");
        if (attendancePercent < requiredAttendancePercent)
            throw new DomainException(
                $"Attendance {attendancePercent}% is below the required {requiredAttendancePercent}%.");
        if (issuedByUserId <= 0)
            throw new DomainException("Issuer is required.");

        var serial = NormalizeRequired(serialNumber, SerialMaxLength, "Serial number is required.");
        var name = NormalizeRequired(studentName, StudentNameMaxLength, "Student name is required.");
        var title = NormalizeRequired(classTitle, ClassTitleMaxLength, "Class title is required.");
        var issuedAt = DateTime.UtcNow;
        var hash = ComputePayloadHash(
            serial,
            enrollment.Id,
            CertificateType.Attendance,
            attendancePercent,
            requiredAttendancePercent,
            presentOrExcusedCount,
            occurrenceCount,
            issuedAt,
            finalPercent: null,
            requiredFinalPercent: null);

        var cert = new Certificate
        {
            EnrollmentId = enrollment.Id,
            Type = CertificateType.Attendance,
            IssuedAt = issuedAt,
            SerialNumber = serial,
            PayloadHash = hash,
            PdfPath = string.Empty,
            AttendancePercent = attendancePercent,
            RequiredAttendancePercent = requiredAttendancePercent,
            PresentOrExcusedCount = presentOrExcusedCount,
            OccurrenceCount = occurrenceCount,
            FinalPercent = null,
            RequiredFinalPercent = null,
            StudentName = name,
            ClassTitle = title,
            IssuedByUserId = issuedByUserId
        };
        cert.MarkCreated(currentUserId ?? issuedByUserId);
        return cert;
    }

    /// <summary>P087 — Completion requires Completed enrollment + attendance + minimum final grade.</summary>
    public static Certificate IssueCompletion(
        ClassEnrollment enrollment,
        string serialNumber,
        int attendancePercent,
        int requiredAttendancePercent,
        int presentOrExcusedCount,
        int occurrenceCount,
        int finalPercent,
        int requiredFinalPercent,
        string studentName,
        string classTitle,
        int issuedByUserId,
        int? currentUserId = null)
    {
        if (enrollment is null)
            throw new DomainException("Enrollment is required.");
        if (enrollment.Status != EnrollmentStatus.Completed)
            throw new DomainException("Completion certificate requires enrollment status Completed.");
        if (occurrenceCount <= 0)
            throw new DomainException("At least one session occurrence is required.");
        if (requiredAttendancePercent is < 1 or > 100)
            throw new DomainException("Required attendance percent must be between 1 and 100.");
        if (requiredFinalPercent is < 1 or > 100)
            throw new DomainException("Required final percent must be between 1 and 100.");
        if (attendancePercent < requiredAttendancePercent)
            throw new DomainException(
                $"Attendance {attendancePercent}% is below the required {requiredAttendancePercent}%.");
        if (finalPercent < requiredFinalPercent)
            throw new DomainException(
                $"Final grade {finalPercent}% is below the required {requiredFinalPercent}%.");
        if (issuedByUserId <= 0)
            throw new DomainException("Issuer is required.");

        var serial = NormalizeRequired(serialNumber, SerialMaxLength, "Serial number is required.");
        var name = NormalizeRequired(studentName, StudentNameMaxLength, "Student name is required.");
        var title = NormalizeRequired(classTitle, ClassTitleMaxLength, "Class title is required.");
        var issuedAt = DateTime.UtcNow;
        var hash = ComputePayloadHash(
            serial,
            enrollment.Id,
            CertificateType.Completion,
            attendancePercent,
            requiredAttendancePercent,
            presentOrExcusedCount,
            occurrenceCount,
            issuedAt,
            finalPercent,
            requiredFinalPercent);

        var cert = new Certificate
        {
            EnrollmentId = enrollment.Id,
            Type = CertificateType.Completion,
            IssuedAt = issuedAt,
            SerialNumber = serial,
            PayloadHash = hash,
            PdfPath = string.Empty,
            AttendancePercent = attendancePercent,
            RequiredAttendancePercent = requiredAttendancePercent,
            PresentOrExcusedCount = presentOrExcusedCount,
            OccurrenceCount = occurrenceCount,
            FinalPercent = finalPercent,
            RequiredFinalPercent = requiredFinalPercent,
            StudentName = name,
            ClassTitle = title,
            IssuedByUserId = issuedByUserId
        };
        cert.MarkCreated(currentUserId ?? issuedByUserId);
        return cert;
    }

    public void SetPdfPath(string pdfPath, int? currentUserId = null)
    {
        PdfPath = NormalizeRequired(pdfPath, PdfPathMaxLength, "PDF path is required.");
        MarkUpdated(currentUserId);
    }

    public static string ComputePayloadHash(
        string serialNumber,
        int enrollmentId,
        CertificateType type,
        int attendancePercent,
        int requiredAttendancePercent,
        int presentOrExcusedCount,
        int occurrenceCount,
        DateTime issuedAtUtc,
        int? finalPercent,
        int? requiredFinalPercent)
    {
        var canonical =
            $"{serialNumber}|{enrollmentId}|{type}|{attendancePercent}|{requiredAttendancePercent}|{presentOrExcusedCount}|{occurrenceCount}|{finalPercent}|{requiredFinalPercent}|{issuedAtUtc:O}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string NormalizeRequired(string value, int maxLength, string emptyMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException(emptyMessage);
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException($"Value exceeds {maxLength} characters.");
        return trimmed;
    }
}
