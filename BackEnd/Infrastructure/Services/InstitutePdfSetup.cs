using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>Shared QuestPDF Community license + Vazirmatn (SIL OFL) for institute PDFs.</summary>
internal static class InstitutePdfSetup
{
    public const string FontName = "Vazirmatn";

    private static readonly object Gate = new();
    private static bool _ready;

    public static void Ensure()
    {
        if (_ready)
            return;
        lock (Gate)
        {
            if (_ready)
                return;

            QuestPDF.Settings.License = LicenseType.Community;
            var assembly = typeof(InstitutePdfSetup).Assembly;
            var resource = assembly.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("Vazirmatn-Regular.ttf", StringComparison.OrdinalIgnoreCase));
            if (resource is null)
                throw new InvalidOperationException("Vazirmatn font resource is missing.");
            using var stream = assembly.GetManifestResourceStream(resource)!;
            FontManager.RegisterFontWithCustomName(FontName, stream);
            _ready = true;
        }
    }
}
