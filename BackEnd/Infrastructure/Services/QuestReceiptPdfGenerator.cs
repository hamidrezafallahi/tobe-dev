using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>P059 — payment receipt PDF. Font: Vazirmatn (SIL OFL).</summary>
public class QuestReceiptPdfGenerator(IOptions<InstituteOptions> instituteOptions) : IReceiptPdfGenerator
{
    private static readonly CultureInfo Fa = CultureInfo.GetCultureInfo("fa-IR");
    private string DisplayName =>
        string.IsNullOrWhiteSpace(instituteOptions.Value.DisplayName)
            ? "کالج زبان tobe"
            : instituteOptions.Value.DisplayName.Trim();

    public byte[] Generate(PaymentReceiptModel model)
    {
        InstitutePdfSetup.Ensure();
        var instituteName = DisplayName;
        var method = model.Method switch
        {
            "Cash" => "نقد",
            "Card" => "کارت",
            "Transfer" => "واریز",
            _ => model.Method
        };
        var currency = string.Equals(model.Currency, "IRR", StringComparison.OrdinalIgnoreCase)
            ? "ریال"
            : model.Currency;
        var paidAt = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(model.PaidAt, DateTimeKind.Utc),
            TimeZoneInfo.Utc).ToString("yyyy/MM/dd HH:mm", Fa);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(36);
                page.PageColor(Colors.White);
                page.ContentFromRightToLeft();
                page.DefaultTextStyle(x => x.FontFamily(InstitutePdfSetup.FontName).FontSize(11).FontColor(Colors.Grey.Darken3));

                page.Header().Column(h =>
                {
                    h.Item().AlignCenter().Text("رسید پرداخت").FontSize(18).SemiBold().FontColor(Colors.Blue.Darken3);
                    h.Item().AlignCenter().Text(instituteName).FontSize(12);
                    h.Item().PaddingTop(8).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                });

                page.Content().PaddingTop(16).Column(col =>
                {
                    col.Spacing(8);
                    Row(col, "شماره رسید", model.PaymentId.ToString(Fa));
                    Row(col, "شماره فاکتور", model.InvoiceId.ToString(Fa));
                    Row(col, "دانش‌آموز", model.StudentName);
                    Row(col, "ایمیل", model.StudentEmail);
                    if (!string.IsNullOrWhiteSpace(model.ClassTitle))
                        Row(col, "کلاس", model.ClassTitle);
                    Row(col, "مبلغ", $"{model.Amount.ToString("N0", Fa)} {currency}");
                    Row(col, "روش پرداخت", method);
                    if (!string.IsNullOrWhiteSpace(model.ReferenceCode))
                        Row(col, "شماره پیگیری", model.ReferenceCode);
                    Row(col, "تاریخ پرداخت", paidAt);
                    Row(col, "دریافت‌کننده", model.ReceivedByName);
                    Row(col, "جمع فاکتور", $"{model.InvoiceNet.ToString("N0", Fa)} {currency}");
                    Row(col, "پرداخت‌شده", $"{model.InvoicePaid.ToString("N0", Fa)} {currency}");
                    Row(col, "مانده", $"{model.InvoiceRemaining.ToString("N0", Fa)} {currency}");
                });

                page.Footer().AlignCenter().Text("این رسید برای بایگانی پذیرش است.").FontSize(9).FontColor(Colors.Grey.Medium);
            });
        }).GeneratePdf();
    }

    private static void Row(ColumnDescriptor col, string label, string value)
    {
        col.Item().Row(row =>
        {
            row.ConstantItem(110).Text(label).SemiBold();
            row.RelativeItem().Text(value);
        });
    }
}
