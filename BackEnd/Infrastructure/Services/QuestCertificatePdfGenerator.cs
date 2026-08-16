using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>P086–P087 — institute-template certificate PDFs. Font: Vazirmatn (SIL OFL).</summary>
public class QuestCertificatePdfGenerator(IOptions<InstituteOptions> instituteOptions) : ICertificatePdfGenerator
{
    private static readonly CultureInfo Fa = CultureInfo.GetCultureInfo("fa-IR");
    private string DisplayName =>
        string.IsNullOrWhiteSpace(instituteOptions.Value.DisplayName)
            ? "کالج زبان tobe"
            : instituteOptions.Value.DisplayName.Trim();

    public byte[] GenerateAttendance(AttendanceCertificatePdfModel model)
    {
        InstitutePdfSetup.Ensure();
        var instituteName = DisplayName;
        var issued = model.IssuedAtUtc.ToUniversalTime().ToString("yyyy/MM/dd", Fa);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(48);
                page.PageColor(Colors.White);
                page.ContentFromRightToLeft();
                page.DefaultTextStyle(x => x
                    .FontFamily(InstitutePdfSetup.FontName)
                    .FontSize(12)
                    .FontColor(Colors.Grey.Darken3));

                page.Header().Column(h =>
                {
                    h.Item().AlignCenter().Text(instituteName).FontSize(14).FontColor(Colors.Blue.Darken2);
                    h.Item().AlignCenter().Text("گواهی حضور").FontSize(26).SemiBold().FontColor(Colors.Blue.Darken3);
                    h.Item().PaddingTop(10).LineHorizontal(1f).LineColor(Colors.Blue.Darken3);
                });

                page.Content().PaddingTop(28).Column(col =>
                {
                    col.Spacing(10);
                    col.Item().AlignCenter().Text("این گواهی تأیید می‌کند که").FontSize(13);
                    col.Item().AlignCenter().Text(model.StudentName).FontSize(22).SemiBold().FontColor(Colors.Blue.Darken3);
                    col.Item().AlignCenter()
                        .Text($"در کلاس «{model.ClassTitle}» با درصد حضور {model.AttendancePercent.ToString(Fa)}٪ شرکت داشته است.")
                        .FontSize(13);
                    col.Item().PaddingTop(8).AlignCenter()
                        .Text(
                            $"حاضر/موجه: {model.PresentOrExcusedCount.ToString(Fa)} از {model.OccurrenceCount.ToString(Fa)} جلسه · حداقل لازم: {model.RequiredAttendancePercent.ToString(Fa)}٪")
                        .FontSize(11)
                        .FontColor(Colors.Grey.Darken1);

                    col.Item().PaddingTop(24).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text($"شماره سریال: {model.SerialNumber}").SemiBold();
                            c.Item().Text($"تاریخ صدور: {issued}");
                        });
                        row.RelativeItem().AlignLeft().Column(c =>
                        {
                            c.Item().Text($"اثر انگشت داده: {ShortHash(model.PayloadHash)}")
                                .FontSize(9)
                                .FontColor(Colors.Grey.Medium);
                        });
                    });
                });

                page.Footer().Column(f =>
                {
                    f.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                    f.Item().PaddingTop(6).AlignCenter()
                        .Text("گواهی حضور بر اساس درصد Present+Excused صادر شده است.")
                        .FontSize(9)
                        .FontColor(Colors.Grey.Medium);
                });
            });
        }).GeneratePdf();
    }

    public byte[] GenerateCompletion(CompletionCertificatePdfModel model)
    {
        InstitutePdfSetup.Ensure();
        var instituteName = DisplayName;
        var issued = model.IssuedAtUtc.ToUniversalTime().ToString("yyyy/MM/dd", Fa);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(48);
                page.PageColor(Colors.White);
                page.ContentFromRightToLeft();
                page.DefaultTextStyle(x => x
                    .FontFamily(InstitutePdfSetup.FontName)
                    .FontSize(12)
                    .FontColor(Colors.Grey.Darken3));

                page.Header().Column(h =>
                {
                    h.Item().AlignCenter().Text(instituteName).FontSize(14).FontColor(Colors.Teal.Darken2);
                    h.Item().AlignCenter().Text("گواهی اتمام دوره").FontSize(26).SemiBold().FontColor(Colors.Teal.Darken3);
                    h.Item().PaddingTop(10).LineHorizontal(1f).LineColor(Colors.Teal.Darken3);
                });

                page.Content().PaddingTop(28).Column(col =>
                {
                    col.Spacing(10);
                    col.Item().AlignCenter().Text("این گواهی تأیید می‌کند که").FontSize(13);
                    col.Item().AlignCenter().Text(model.StudentName).FontSize(22).SemiBold().FontColor(Colors.Teal.Darken3);
                    col.Item().AlignCenter()
                        .Text($"کلاس «{model.ClassTitle}» را با موفقیت به پایان رسانده است.")
                        .FontSize(13);
                    col.Item().PaddingTop(8).AlignCenter()
                        .Text(
                            $"حضور: {model.AttendancePercent.ToString(Fa)}٪ (حداقل {model.RequiredAttendancePercent.ToString(Fa)}٪) · نمره نهایی: {model.FinalPercent.ToString(Fa)}٪ (حداقل {model.RequiredFinalPercent.ToString(Fa)}٪)")
                        .FontSize(11)
                        .FontColor(Colors.Grey.Darken1);
                    col.Item().AlignCenter()
                        .Text(
                            $"حاضر/موجه: {model.PresentOrExcusedCount.ToString(Fa)} از {model.OccurrenceCount.ToString(Fa)} جلسه")
                        .FontSize(11)
                        .FontColor(Colors.Grey.Darken1);

                    col.Item().PaddingTop(24).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text($"شماره سریال: {model.SerialNumber}").SemiBold();
                            c.Item().Text($"تاریخ صدور: {issued}");
                        });
                        row.RelativeItem().AlignLeft().Column(c =>
                        {
                            c.Item().Text($"اثر انگشت داده: {ShortHash(model.PayloadHash)}")
                                .FontSize(9)
                                .FontColor(Colors.Grey.Medium);
                        });
                    });
                });

                page.Footer().Column(f =>
                {
                    f.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                    f.Item().PaddingTop(6).AlignCenter()
                        .Text("گواهی اتمام: وضعیت Completed + حضور و نمرهٔ حداقل.")
                        .FontSize(9)
                        .FontColor(Colors.Grey.Medium);
                });
            });
        }).GeneratePdf();
    }

    private static string ShortHash(string hash)
        => hash.Length <= 16 ? hash : $"{hash[..8]}…{hash[^8..]}";
}
