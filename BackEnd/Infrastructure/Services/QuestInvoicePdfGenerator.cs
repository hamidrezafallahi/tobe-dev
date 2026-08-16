using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>P060 — institute-template invoice PDF. Font: Vazirmatn (SIL OFL).</summary>
public class QuestInvoicePdfGenerator(IOptions<InstituteOptions> instituteOptions) : IInvoicePdfGenerator
{
    private static readonly CultureInfo Fa = CultureInfo.GetCultureInfo("fa-IR");
    private string DisplayName =>
        string.IsNullOrWhiteSpace(instituteOptions.Value.DisplayName)
            ? "کالج زبان tobe"
            : instituteOptions.Value.DisplayName.Trim();

    public byte[] Generate(InvoicePdfModel model)
    {
        InstitutePdfSetup.Ensure();
        var instituteName = DisplayName;
        var currency = string.Equals(model.Currency, "IRR", StringComparison.OrdinalIgnoreCase)
            ? "ریال"
            : model.Currency;
        var status = model.Status switch
        {
            "Draft" => "پیش‌نویس",
            "Issued" => "صادرشده",
            "PartiallyPaid" => "نیمه‌پرداخت",
            "Paid" => "پرداخت‌شده",
            "Void" => "باطل",
            "Overdue" => "سررسیدگذشته",
            _ => model.Status
        };

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.PageColor(Colors.White);
                page.ContentFromRightToLeft();
                page.DefaultTextStyle(x => x
                    .FontFamily(InstitutePdfSetup.FontName)
                    .FontSize(11)
                    .FontColor(Colors.Grey.Darken3));

                page.Header().Column(h =>
                {
                    h.Item().AlignCenter().Text(instituteName).FontSize(14).FontColor(Colors.Blue.Darken2);
                    h.Item().AlignCenter().Text("فاکتور شهریه").FontSize(20).SemiBold().FontColor(Colors.Blue.Darken3);
                    h.Item().PaddingTop(8).LineHorizontal(0.75f).LineColor(Colors.Blue.Darken3);
                });

                page.Content().PaddingTop(16).Column(col =>
                {
                    col.Spacing(6);
                    MetaRow(col, "شماره فاکتور", model.InvoiceId.ToString(Fa));
                    MetaRow(col, "تاریخ صدور", model.IssueDate.ToString("yyyy/MM/dd", Fa));
                    MetaRow(col, "سررسید", model.DueDate.ToString("yyyy/MM/dd", Fa));
                    MetaRow(col, "وضعیت", status);
                    MetaRow(col, "دانش‌آموز", model.StudentName);
                    MetaRow(col, "ایمیل", model.StudentEmail);
                    if (!string.IsNullOrWhiteSpace(model.ClassTitle))
                        MetaRow(col, "کلاس", model.ClassTitle);

                    col.Item().PaddingTop(16).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text("شرح");
                            header.Cell().Element(HeaderCell).AlignCenter().Text("تعداد");
                            header.Cell().Element(HeaderCell).AlignCenter().Text("مبلغ واحد");
                            header.Cell().Element(HeaderCell).AlignCenter().Text("جمع");
                        });

                        foreach (var line in model.Lines)
                        {
                            table.Cell().Element(BodyCell).Text(line.Description);
                            table.Cell().Element(BodyCell).AlignCenter().Text(line.Quantity.ToString(Fa));
                            table.Cell().Element(BodyCell).AlignCenter()
                                .Text($"{line.UnitAmount.ToString("N0", Fa)} {currency}");
                            table.Cell().Element(BodyCell).AlignCenter()
                                .Text($"{line.LineTotal.ToString("N0", Fa)} {currency}");
                        }
                    });

                    col.Item().PaddingTop(16).AlignLeft().Width(280).Column(totals =>
                    {
                        totals.Spacing(4);
                        TotalRow(totals, "جمع", $"{model.TotalAmount.ToString("N0", Fa)} {currency}");
                        TotalRow(totals, "تخفیف", $"{model.DiscountAmount.ToString("N0", Fa)} {currency}");
                        TotalRow(totals, "خالص", $"{model.NetAmount.ToString("N0", Fa)} {currency}", bold: true);
                        TotalRow(totals, "پرداخت‌شده", $"{model.PaidAmount.ToString("N0", Fa)} {currency}");
                        TotalRow(totals, "مانده", $"{model.RemainingAmount.ToString("N0", Fa)} {currency}", bold: true);
                    });
                });

                page.Footer().Column(f =>
                {
                    f.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                    f.Item().PaddingTop(6).AlignCenter()
                        .Text("این فاکتور با قالب آموزشگاه صادر شده و برای بایگانی پذیرش است.")
                        .FontSize(9)
                        .FontColor(Colors.Grey.Medium);
                });
            });
        }).GeneratePdf();
    }

    private static void MetaRow(ColumnDescriptor col, string label, string value)
    {
        col.Item().Row(row =>
        {
            row.ConstantItem(110).Text(label).SemiBold();
            row.RelativeItem().Text(value);
        });
    }

    private static void TotalRow(ColumnDescriptor col, string label, string value, bool bold = false)
    {
        col.Item().Row(row =>
        {
            row.RelativeItem().Text(label).SemiBold();
            var item = row.ConstantItem(160).AlignLeft();
            if (bold)
                item.Text(value).SemiBold();
            else
                item.Text(value);
        });
    }

    private static IContainer HeaderCell(IContainer container) =>
        container
            .Background(Colors.Blue.Darken3)
            .PaddingVertical(6)
            .PaddingHorizontal(8)
            .DefaultTextStyle(x => x.FontColor(Colors.White).SemiBold().FontSize(10));

    private static IContainer BodyCell(IContainer container) =>
        container
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten2)
            .PaddingVertical(6)
            .PaddingHorizontal(8);
}
