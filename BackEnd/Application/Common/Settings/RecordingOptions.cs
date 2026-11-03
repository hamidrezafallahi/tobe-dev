namespace LanguageInstitute.Application.Common.Settings;

/// <summary>
/// Whether teachers can record classes (Recordings__Mode). <c>off</c> (default): the record button is shown
/// disabled with the reason, and the server refuses to start one. <c>browser</c>: the teacher's browser records
/// the class tab and uploads it in parts (Chrome/Edge on a computer; needs no extra server CPU).
/// Server-side recording with LiveKit Egress is the planned third mode: docs/architecture/recording-egress-design.md.
/// </summary>
public class RecordingOptions
{
    public const string SectionName = "Recordings";

    public const string Off = "off";
    public const string Browser = "browser";

    public string Mode { get; set; } = Off;

    /// <summary>The mode the client is told: anything but a known mode counts as off.</summary>
    public string Current => string.Equals(Mode?.Trim(), Browser, StringComparison.OrdinalIgnoreCase) ? Browser : Off;

    public bool Enabled => Current != Off;
}
