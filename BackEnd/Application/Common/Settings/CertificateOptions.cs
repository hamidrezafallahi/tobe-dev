namespace LanguageInstitute.Application.Common.Settings;

/// <summary>P086–P087 — certificate thresholds. Surfaced by P095 GET /api/Features (config is source of truth).</summary>
public class CertificateOptions
{
    public const string SectionName = "Certificates";

    /// <summary>Minimum Present+Excused percent for Attendance and Completion certificates.</summary>
    public int MinAttendancePercent { get; set; } = 80;

    /// <summary>P087 — minimum weighted final grade percent for Completion certificates.</summary>
    public int MinFinalPercent { get; set; } = 70;
}
