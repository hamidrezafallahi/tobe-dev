namespace LanguageInstitute.Application.Common.Settings;

/// <summary>Temporary candidate-release write policy. This is not authorization to migrate data.
/// Keep disabled on existing installations until the coordinated UI and operator readiness gate.
/// Remove this compatibility switch and retired handlers at final cutover.</summary>
public sealed class ProgramCutoverOptions
{
    public const string Section = "ProgramCutover";
    public bool ProgramOnlyWrites { get; set; }
}
