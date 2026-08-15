namespace LanguageInstitute.Application.Common.Interfaces;

public record AttendanceCertificatePdfModel(
    string SerialNumber,
    string StudentName,
    string ClassTitle,
    int AttendancePercent,
    int RequiredAttendancePercent,
    int PresentOrExcusedCount,
    int OccurrenceCount,
    DateTime IssuedAtUtc,
    string PayloadHash);

public record CompletionCertificatePdfModel(
    string SerialNumber,
    string StudentName,
    string ClassTitle,
    int AttendancePercent,
    int RequiredAttendancePercent,
    int FinalPercent,
    int RequiredFinalPercent,
    int PresentOrExcusedCount,
    int OccurrenceCount,
    DateTime IssuedAtUtc,
    string PayloadHash);

public interface ICertificatePdfGenerator
{
    byte[] GenerateAttendance(AttendanceCertificatePdfModel model);
    byte[] GenerateCompletion(CompletionCertificatePdfModel model);
}
