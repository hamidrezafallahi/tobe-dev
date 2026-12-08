using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using LanguageInstitute.Application.Dtos;

namespace Api.Controllers;

internal static class UsersWorkbookExport
{
    internal const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private static readonly string[] Headers = ["ID", "FullName", "Email", "Phone", "Role", "IsActive", "MustChangePassword"];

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
                    TextCell(user.FullName), TextCell(user.Email), TextCell(user.Phone ?? ""), TextCell(user.Role),
                    BooleanCell(user.IsActive), BooleanCell(user.MustChangePassword)) { RowIndex = ++rowIndex });
            }
            writer.WriteEndElement();
            writer.WriteEndElement();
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
