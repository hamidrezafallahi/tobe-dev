using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using LanguageInstitute.Application.Dtos;

namespace Api.Controllers;

internal static class UsersWorkbookExport
{
    internal const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private static readonly string[] Headers = UsersWorkbookImport.ExportHeaders;

    public static byte[] Write(IReadOnlyList<UserDto> users, CancellationToken ct)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var book = document.AddWorkbookPart();
            var sheet = book.AddNewPart<WorksheetPart>();
            book.Workbook = new Workbook(new Sheets(new Sheet
            {
                Id = book.GetIdOfPart(sheet),
                SheetId = 1,
                Name = "Users"
            }));

            using var writer = OpenXmlWriter.Create(sheet);
            writer.WriteStartElement(new Worksheet());
            writer.WriteStartElement(new SheetData());
            writer.WriteElement(new Row(Headers.Select(TextCell)) { RowIndex = 1 });
            var rowIndex = 1u;
            foreach (var user in users)
            {
                ct.ThrowIfCancellationRequested();
                writer.WriteElement(new Row(
                    new Cell { DataType = CellValues.Number, CellValue = new CellValue(user.Id.ToString(CultureInfo.InvariantCulture)) },
                    TextCell(user.FirstName), TextCell(user.LastName), TextCell(user.Email), TextCell(user.Phone ?? ""), TextCell(user.Role),
                    TextCell(""), BooleanCell(user.IsActive), TextCell(""), TextCell(""), TextCell(""), BooleanCell(user.MustChangePassword)) { RowIndex = ++rowIndex });
            }
            writer.WriteEndElement();
            writer.WriteEndElement();
        }
        return stream.ToArray();
    }

    public static byte[] Template()
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var book = document.AddWorkbookPart();
            var styles = book.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = new Stylesheet(
                new Fonts(new Font()) { Count = 1 },
                new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }),
                    new Fill(new PatternFill { PatternType = PatternValues.Gray125 })) { Count = 2 },
                new Borders(new Border()) { Count = 1 },
                new CellStyleFormats(new CellFormat()) { Count = 1 },
                new CellFormats(new CellFormat(), new CellFormat { NumberFormatId = 49, ApplyNumberFormat = true }) { Count = 2 });
            styles.Stylesheet.Save();
            var users = book.AddNewPart<WorksheetPart>();
            var guide = book.AddNewPart<WorksheetPart>();
            var columns = new Columns();
            for (uint i = 1; i <= 11; i++)
                columns.Append(new Column { Min = i, Max = i, Width = i is 2 or 3 or 4 ? 30 : 22,
                    CustomWidth = true, Style = i is 5 or 7 or 10 ? 1u : 0u });
            users.Worksheet = new Worksheet(columns, new SheetData(
                new Row(UsersWorkbookImport.Headers.Select(TextCell)) { RowIndex = 1 }));
            var notes = new[] {
                new[] { "Column", "Instructions / راهنما" },
                new[] { "ID", "Blank for creation; existing ID for edits / برای ایجاد خالی؛ برای ویرایش شناسه" },
                new[] { "FirstName", "Required for new users / نام" },
                new[] { "LastName", "Required for new users / نام خانوادگی" },
                new[] { "PhoneCountryCode", "ISO country code for national phone input (e.g. IR, US, GB); optional with + international numbers" },
                new[] { "Email", "Optional; may be shared / اختیاری و یکتا در صورت ورود" },
                new[] { "Phone", "Required for creation, text, include country code; may be shared / متن، با کد کشور، قابل اشتراک" },
                new[] { "Role", "Student, Teacher, Staff, Director (subject to permissions)" },
                new[] { "Password", "Required for creation; blank on edits preserves current password / رمز عبور" },
                new[] { "IsActive", "TRUE or blank for new; TRUE/FALSE for edits" },
                new[] { "IsForeignNational", "FALSE = Iranian / ایرانی؛ TRUE = foreign / اتباع" },
                new[] { "Username", "Optional text; Iranian: valid 10-digit national code including leading zero; foreign: manual username" },
                new[] { "Editing", "Blank fields preserve values. Supply both identity fields together to correct identity." },
                new[] { "Privacy", "Keep this workbook private; delete local copies after use. Export omits login identity and passwords." },
            };
            guide.Worksheet = new Worksheet(new Columns(
                new Column { Min = 1, Max = 1, Width = 25, CustomWidth = true },
                new Column { Min = 2, Max = 2, Width = 100, CustomWidth = true }),
                new SheetData(notes.Select((row, i) => new Row(row.Select(TextCell)) { RowIndex = (uint)i + 1 })));
            book.Workbook = new Workbook(new Sheets(
                new Sheet { Id = book.GetIdOfPart(users), SheetId = 1, Name = "Users" },
                new Sheet { Id = book.GetIdOfPart(guide), SheetId = 2, Name = "Guide" }));
            users.Worksheet.Save();
            guide.Worksheet.Save();
            book.Workbook.Save();
        }
        return stream.ToArray();
    }

    private static Cell TextCell(string value) => new()
    {
        DataType = CellValues.InlineString,
        InlineString = new InlineString(new Text(value) { Space = SpaceProcessingModeValues.Preserve })
    };

    private static Cell BooleanCell(bool value) => new()
    {
        DataType = CellValues.Boolean,
        CellValue = new CellValue(value)
    };
}
