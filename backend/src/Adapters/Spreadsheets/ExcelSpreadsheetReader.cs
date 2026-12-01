using System.Globalization;
using System.IO.Compression;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using HouseholdExpenseManager.Api.Exceptions;
using static HouseholdExpenseManager.Api.Adapters.Spreadsheets.SpreadsheetReader;

namespace HouseholdExpenseManager.Api.Adapters.Spreadsheets;

internal static class ExcelSpreadsheetReader
{
    private const int MaxExpandedBytes = 4 * 1024 * 1024;
    private const int MaxPackageParts = 128;
    private const int MaxColumn = 16384;
    private const int MaxSheetNameCharacters = 31;
    private const int ExcelLeapBugSerial = 60;
    private static readonly DateOnly Epoch1900 = new(1899, 12, 31);
    private static readonly DateOnly Epoch1904 = new(1904, 1, 1);

    public static SpreadsheetTable Read(Stream stream, string? selectedSheet)
    {
        try
        {
            CheckPackageSize(stream);
            using var document = SpreadsheetDocument.Open(stream, false,
                new OpenSettings { MaxCharactersInPart = MaxExpandedBytes });
            if (document.DocumentType != SpreadsheetDocumentType.Workbook || document.WorkbookPart is not { Workbook: { } model } workbook)
            {
                throw new BusinessException("Envie uma pasta de trabalho XLSX válida.");
            }

            var sheets = model.Sheets?.Elements<Sheet>()
                .Where(sheet => sheet.State is null || sheet.State.Value == SheetStateValues.Visible)
                .Where(sheet => sheet.Id?.Value is { } id && workbook.GetPartById(id) is WorksheetPart)
                .ToArray() ?? [];
            string[] names = sheets.Select(sheet => sheet.Name?.Value ?? "").ToArray();
            if (names.Length == 0 || names.Any(name => string.IsNullOrWhiteSpace(name) || name.Length > MaxSheetNameCharacters) ||
                names.Distinct().Count() != names.Length)
            {
                throw new BusinessException("O arquivo deve conter pelo menos uma aba visível com nome válido.");
            }

            if (selectedSheet is null && sheets.Length > 1)
            {
                return new(names, null, false, []);
            }

            int position = selectedSheet is null ? 0 : Array.IndexOf(names, selectedSheet);
            if (position < 0)
            {
                throw new BusinessException("Selecione uma aba visível do arquivo.");
            }

            var worksheet = (WorksheetPart)workbook.GetPartById(sheets[position].Id!.Value!);
            string[] sharedStrings = workbook.SharedStringTablePart?.SharedStringTable?
                .Elements<SharedStringItem>().Select(item => item.InnerText).ToArray() ?? [];
            bool date1904 = model.WorkbookProperties?.Date1904?.Value == true;
            return ReadTable(names, names[position], ReadRows(worksheet, sharedStrings, date1904));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or OpenXmlPackageException
            or XmlException or ArgumentException or FormatException or InvalidOperationException or KeyNotFoundException or OverflowException)
        {
            throw new BusinessException("Não foi possível ler o XLSX. Confira se o arquivo abre no Excel e está salvo sem senha.");
        }
    }

    private static void CheckPackageSize(Stream stream)
    {
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            long totalBytes = 0;
            if (zip.Entries.Count > MaxPackageParts || zip.Entries.Any(entry =>
                entry.Length > MaxExpandedBytes || (totalBytes += entry.Length) > MaxExpandedBytes))
            {
                throw new BusinessException("O conteúdo do XLSX excede o limite de importação.");
            }
        }
        stream.Position = 0;
    }

    private static IEnumerable<RawRow> ReadRows(WorksheetPart worksheet, string[] sharedStrings, bool date1904)
    {
        using var reader = OpenXmlReader.Create(worksheet);
        int number = 0;
        while (reader.Read())
        {
            if (!reader.IsStartElement || reader.ElementType != typeof(Row))
            {
                continue;
            }

            if (reader.LoadCurrentElement() is not Row row)
            {
                throw new BusinessException("Não foi possível ler uma linha do XLSX.");
            }
            int current = row.RowIndex?.Value is { } index ? checked((int)index) : number + 1;
            if (current <= number)
            {
                throw new BusinessException("O XLSX contém números de linha inválidos.");
            }
            number = current;
            var cells = new Dictionary<int, RawCell>();
            int column = 0;
            foreach (Cell cell in row.Elements<Cell>())
            {
                int next = cell.CellReference?.Value is { } reference ? ReadColumn(reference) : column + 1;
                if (next <= column || next > MaxColumn)
                {
                    throw new BusinessException("O XLSX contém referências de coluna inválidas.");
                }
                column = next;
                if (cell.CellValue is not null || cell.InlineString is not null || cell.CellFormula is not null)
                {
                    cells.Add(column - 1, ReadCell(cell, sharedStrings));
                }
            }
            if (cells.Count > 0)
            {
                yield return new(number, cells, date1904);
            }
        }
    }

    private static int ReadColumn(string reference)
    {
        const int alphabetSize = 'Z' - 'A' + 1;
        int column = 0;
        foreach (char letter in reference)
        {
            if (letter is < 'A' or > 'Z')
            {
                break;
            }
            column = column * alphabetSize + letter - 'A' + 1;
            if (column > MaxColumn)
            {
                break;
            }
        }
        return column;
    }

    private static RawCell ReadCell(Cell cell, string[] sharedStrings)
    {
        if (cell.CellFormula is not null)
        {
            return new("", Error: "Cole o resultado da fórmula como valor antes de importar.");
        }

        string value = cell.CellValue?.Text ?? "";
        var type = cell.DataType?.Value;
        if (type == CellValues.SharedString)
        {
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) &&
                index < sharedStrings.Length ? new(sharedStrings[index]) : new("", Error: "Texto inválido no XLSX.");
        }
        if (type == CellValues.InlineString)
        {
            return new(cell.InlineString?.InnerText ?? "");
        }
        if (type == CellValues.Date && DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out DateOnly date))
        {
            return new(date.ToString(DateFormat, CultureInfo.InvariantCulture));
        }
        if (type == CellValues.Error || type == CellValues.Boolean)
        {
            return new("", Error: "Informe um valor válido para esta coluna.");
        }
        return new(value, Numeric: type is null || type == CellValues.Number);
    }

    public static bool TryReadDate(string value, bool date1904, out DateOnly date)
    {
        date = default;
        if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal serial) ||
            serial != decimal.Truncate(serial) || serial < 0 || (!date1904 && serial is 0 or ExcelLeapBugSerial))
        {
            return false;
        }

        DateOnly epoch = date1904 ? Epoch1904 : Epoch1900;
        decimal offset = !date1904 && serial > ExcelLeapBugSerial ? serial - 1 : serial;
        if (offset > DateOnly.MaxValue.DayNumber - epoch.DayNumber)
        {
            return false;
        }
        date = epoch.AddDays((int)offset);
        return true;
    }
}
