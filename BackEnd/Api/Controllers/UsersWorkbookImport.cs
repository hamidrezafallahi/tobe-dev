using System.Globalization;
using System.IO.Compression;
using System.Xml;
using Common;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Identity;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Application.Features.Users;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>Number of users created and updated, and the rows that could not be saved.</summary>
public sealed record UsersImportResult(int Created, int Updated, IReadOnlyList<UsersImportError> Errors);

/// <summary>Excel row number and localizable error details.</summary>
public sealed record UsersImportError(
    uint Row, string Code, IReadOnlyDictionary<string, object>? Args, IReadOnlyList<FieldError>? FieldErrors);

internal static class UsersWorkbookImport
{
    internal const int MaxFileBytes = 2 * 1024 * 1024;
    private const int MaxRows = 500;
    private const int MaxExpandedBytes = 16 * 1024 * 1024;
    internal static readonly string[] Headers = ["ID", "FirstName", "LastName", "Email", "Phone", "Role", "Password", "IsActive", "IsForeignNational", "Username", "PhoneCountryCode"];
    internal static readonly string[] ExportHeaders = [..Headers, "MustChangePassword"];

    public static async Task<ServiceResult<UsersImportResult>> RunAsync(
        IFormFile file, int? actorId, IServiceScopeFactory scopeFactory, CancellationToken ct)
    {
        if (file.Length == 0 || !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return ServiceResult<UsersImportResult>.Failed("Select an Excel workbook in XLSX format.");
        if (file.Length > MaxFileBytes)
            return ServiceResult<UsersImportResult>.Failed("The Excel workbook cannot exceed 2 MB.", 413);

        List<ImportRow> rows;
        try
        {
            using var stream = new MemoryStream((int)file.Length);
            await file.CopyToAsync(stream, ct);
            stream.Position = 0;
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (archive.Entries.Count > 256 || archive.Entries.Sum(entry => entry.Length) > MaxExpandedBytes)
                    return ServiceResult<UsersImportResult>.Failed("The Excel workbook is too complex.");
            }

            stream.Position = 0;
            rows = ReadRows(stream, ct);
        }
        catch (WorkbookFormatException ex)
        {
            return ServiceResult<UsersImportResult>.Failed(ex.Message);
        }
        catch (Exception ex) when (ex is OpenXmlPackageException or FileFormatException or
                                   XmlException or ArgumentException or IOException or InvalidDataException or
                                   InvalidOperationException or OverflowException)
        {
            return ServiceResult<UsersImportResult>.Failed("The Excel workbook could not be read.");
        }

        var created = 0;
        var updated = 0;
        var errors = new List<UsersImportError>();
        var seenIds = new HashSet<int>();
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            var validationError = row.Validate(actorId, seenIds);
            if (validationError is not null)
            {
                errors.Add(ToRowError(row.Number, ServiceResponse.Failed(validationError)));
                continue;
            }

            // Each row has its own DbContext so a rejected edit cannot be committed by a later row.
            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            ServiceResult<UserDto> result;
            if (row.Id is int id)
            {
                result = await sender.Send(new UpdateUserCommand(
                    id, row.FirstName, row.LastName, row.Phone, row.Role, row.IsActive, row.Password, actorId,
                    KeepEmptyProfileFields: true, Email: row.Email,
                    IsForeignNational: row.IsForeignNational, Username: row.Username, PhoneCountryCode: row.PhoneCountryCode), ct);
            }
            else
            {
                try
                {
                    result = await sender.Send(new CreateUserCommand(
                        row.Email, row.Password ?? "", row.FirstName ?? "", row.LastName ?? "", row.Role ?? "", row.Phone, actorId,
                        row.IsForeignNational, row.Username, row.PhoneCountryCode), ct);
                }
                catch (DbUpdateException ex) when (ex.IsUniqueViolation())
                {
                    var failure = DatabaseErrorMapper.Map(ex);
                    result = ServiceResult<UserDto>.Conflict(failure?.Message ?? "This item already exists.");
                }
            }

            if (!result.IsSuccess)
                errors.Add(ToRowError(row.Number, result));
            else if (row.Id.HasValue)
                updated++;
            else
                created++;
        }

        return ServiceResult<UsersImportResult>.Ok(new(created, updated, errors));
    }

    private static List<ImportRow> ReadRows(Stream stream, CancellationToken ct)
    {
        using var workbook = SpreadsheetDocument.Open(stream, false);
        var part = workbook.WorkbookPart;
        var sheetId = part?.Workbook.Sheets?.Elements<Sheet>().FirstOrDefault()?.Id?.Value;
        if (part is null || sheetId is null || !part.TryGetPartById(sheetId, out var sheetPart) ||
            sheetPart is not WorksheetPart worksheet)
            throw new WorkbookFormatException("The Excel workbook could not be read.");

        var shared = part.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
            .Select(item => ReadText(item)).ToArray() ?? [];
        var sheetRows = worksheet.Worksheet.GetFirstChild<SheetData>()?.Elements<Row>().GetEnumerator();
        using var iterator = sheetRows;
        if (iterator is null || !iterator.MoveNext() || iterator.Current.RowIndex?.Value != 1)
            throw new WorkbookFormatException("Use the column headings from the Excel template.");
        var header = ReadCells(iterator.Current, shared, ExportHeaders.Length);
        var actualHeaders = header.Values.TakeWhile(value => value is not null).ToArray();
        if (header.Invalid || header.Values.Skip(actualHeaders.Length).Any(value => value is not null) ||
            !(Headers.SequenceEqual(actualHeaders, StringComparer.OrdinalIgnoreCase) ||
              ExportHeaders.SequenceEqual(actualHeaders, StringComparer.OrdinalIgnoreCase)))
            throw new WorkbookFormatException("Use the column headings from the Excel template.");
        int columnCount = actualHeaders.Length;

        var rows = new List<ImportRow>();
        uint lastRow = 1;
        while (iterator.MoveNext())
        {
            ct.ThrowIfCancellationRequested();
            var excelRow = iterator.Current;
            var rowNumber = excelRow.RowIndex?.Value ?? lastRow + 1;
            if (rowNumber <= lastRow || rowNumber > 1_048_576)
                throw new WorkbookFormatException("The Excel workbook could not be read.");
            lastRow = rowNumber;
            var (values, invalid) = ReadCells(excelRow, shared, columnCount);
            if (!invalid && values.All(value => value is null))
                continue;
            if (rows.Count == MaxRows)
                throw new WorkbookFormatException("Import at most 500 users per Excel workbook.");
            rows.Add(new ImportRow(rowNumber, values, invalid));
        }

        if (rows.Count == 0)
            throw new WorkbookFormatException("The Excel workbook contains no users.");
        return rows;
    }

    private static (string?[] Values, bool Invalid) ReadCells(Row row, string[] shared, int columnCount)
    {
        var values = new string?[ExportHeaders.Length];
        var next = 0;
        foreach (var cell in row.Elements<Cell>())
        {
            var reference = cell.CellReference?.Value;
            var column = next;
            if (!string.IsNullOrEmpty(reference))
            {
                column = reference.Length >= 2 && char.IsAsciiDigit(reference[1])
                    ? reference[0] - 'A'
                    : ExportHeaders.Length;
            }

            if (cell.CellFormula is not null || cell.DataType?.Value == CellValues.Error)
                return (values, true);

            var value = cell.InlineString is { } inline ? ReadText(inline) : cell.CellValue?.Text;
            if (cell.DataType?.Value == CellValues.SharedString)
            {
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= shared.Length)
                    return (values, true);
                value = shared[index];
            }
            if (cell.DataType?.Value == CellValues.Boolean)
                value = value switch { "1" => "true", "0" => "false", _ => value };

            if (column < next || column >= columnCount)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    return (values, true);
                continue;
            }

            next = column + 1;
            // Do not guess missing leading zeros or silently accept Excel scientific notation.
            // Username and phone are identifiers, not numeric quantities.
            if (row.RowIndex?.Value != 1 && (column == 9 || column == 4) && !string.IsNullOrWhiteSpace(value) &&
                cell.DataType?.Value != CellValues.InlineString && cell.DataType?.Value != CellValues.SharedString && cell.DataType?.Value != CellValues.String)
                return (values, true);
            if (!string.IsNullOrWhiteSpace(value))
                values[column] = column == 6 && row.RowIndex?.Value != 1 ? value : value.Trim();
        }
        return (values, false);
    }

    private static string ReadText(DocumentFormat.OpenXml.OpenXmlCompositeElement item)
        => string.Concat(item.ChildElements.Select(child => child switch
        {
            Text text => text.Text,
            Run run => run.Text?.Text,
            _ => null
        }));

    private static UsersImportError ToRowError(uint row, ServiceResponse failure)
    {
        ErrorCatalog.Describe(failure);
        return new(row, failure.Code ?? ErrorCodes.BadRequest, failure.Args, failure.FieldErrors);
    }

    private sealed class WorkbookFormatException(string message) : Exception(message);

    private sealed class ImportRow(uint number, string?[] values, bool invalid)
    {
        public uint Number { get; } = number;
        public int? Id { get; private set; }
        public bool? IsActive { get; private set; }
        public bool? IsForeignNational { get; private set; }
        public string? Username => values[9];
        public string? FirstName => values[1];
        public string? LastName => values[2];
        public string? PhoneCountryCode => values[10];
        public string? Email => values[3];
        public string? Phone => values[4] is { } phone ? LatinDigits(phone) : null;
        public string? Role => values[5];
        public string? Password => values[6];

        public string? Validate(int? actorId, HashSet<int> seenIds)
        {
            if (invalid)
                return "Use plain values in the Excel template columns.";
            if (values[0] is { } idText)
            {
                if (!int.TryParse(LatinDigits(idText), NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                    return "ID must be a positive whole number.";
                Id = id;
                if (seenIds.Contains(id))
                    return "ID is repeated in the Excel workbook.";
            }
            if (FirstName?.Length > 100 || LastName?.Length > 100 || Email?.Length > 256 || Phone?.Length > 128)
                return "The name, email or phone is too long.";
            if (Id is null && (string.IsNullOrWhiteSpace(FirstName) || string.IsNullOrWhiteSpace(LastName)))
                return "First name and last name are required (maximum 100 characters each).";
            if (Password is { Length: < 8 or > 256 })
                return "Use a password between 8 and 256 characters.";
            if (values[7] is { } activeText)
            {
                if (!bool.TryParse(activeText, out var active))
                    return "Use TRUE or FALSE for IsActive.";
                if (Id is null && !active)
                    return "New users must be active.";
                if (Id.HasValue && Id == actorId && !active)
                    return "You cannot deactivate your own account.";
                IsActive = active;
            }
            if (values[8] is { } foreignText)
            {
                if (!bool.TryParse(foreignText, out var foreign))
                    return "Use TRUE or FALSE for IsForeignNational.";
                IsForeignNational = foreign;
            }
            if (Id is null || IsForeignNational is not null || Username is not null)
            {
                if (IsForeignNational is not bool foreign)
                    return "Choose nationality.";
                if (LoginNamePolicy.Username(Username, foreign).State == IdentityValueState.Invalid)
                    return foreign ? "Use a valid username." : "Use a valid national code.";
            }
            // MustChangePassword is a read-only export column; never use it to update an account.
            if (Id is int existingId)
                seenIds.Add(existingId);
            return null;
        }

        private static string LatinDigits(string value) => string.Create(value.Length, value, (output, input) =>
        {
            for (var i = 0; i < input.Length; i++)
                output[i] = input[i] switch
                {
                    >= '۰' and <= '۹' => (char)('0' + input[i] - '۰'),
                    >= '٠' and <= '٩' => (char)('0' + input[i] - '٠'),
                    var c => c
                };
        });
    }
}
