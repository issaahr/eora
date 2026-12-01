using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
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
    private const int MaxDateSerialDigits = 7;
    private const uint FirstBuiltInCalendarFormatId = 14;
    private const uint LastBuiltInCalendarFormatId = 17;
    private const uint BuiltInCalendarWithTimeFormatId = 22;
    private static readonly Regex FormatLiterals = new("\"[^\"]*\"|\\[(?<annotation>[^\\]]*)\\]|[\\\\_*].",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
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
            var dateStyles = FindDateStyles(workbook.WorkbookStylesPart?.Stylesheet);
            return ReadTable(names, names[position], ReadRows(worksheet, sharedStrings, date1904, dateStyles));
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

    [Flags]
    internal enum CalendarSections { None = 0, Positive = 1, Zero = 2 }

    private static Dictionary<uint, CalendarSections> FindDateStyles(Stylesheet? stylesheet)
    {
        Dictionary<uint, CalendarSections> customDates = [];
        foreach (var format in stylesheet?.NumberingFormats?.Elements<NumberingFormat>() ?? [])
        {
            if (format.NumberFormatId?.Value is uint id && format.FormatCode?.Value is { } code &&
                !customDates.TryAdd(id, GetCalendarSections(code)))
            {
                throw new BusinessException("O XLSX contém formatos numéricos com identificadores repetidos.");
            }
        }

        Dictionary<uint, CalendarSections> result = [];
        var baseFormats = stylesheet?.CellStyleFormats?.Elements<CellFormat>().ToArray() ?? [];
        uint index = 0;
        foreach (var format in stylesheet?.CellFormats?.Elements<CellFormat>() ?? [])
        {
            uint? baseId = format.FormatId?.Value is uint baseIndex && baseIndex < baseFormats.Length
                ? baseFormats[baseIndex].NumberFormatId?.Value : null;
            uint id = (format.ApplyNumberFormat?.Value == false ? baseId : format.NumberFormatId?.Value ?? baseId) ?? 0;
            // Localized implicit formats can represent either a date or a time depending on the Excel locale.
            var sections = id is >= FirstBuiltInCalendarFormatId and <= LastBuiltInCalendarFormatId or BuiltInCalendarWithTimeFormatId
                ? CalendarSections.Positive | CalendarSections.Zero : customDates.GetValueOrDefault(id);
            if (sections != CalendarSections.None)
            {
                result.Add(index, sections);
            }
            index++;
        }
        return result;
    }

    private static CalendarSections GetCalendarSections(string code)
    {
        bool conditional = false;
        string tokens = FormatLiterals.Replace(code, match =>
        {
            string annotation = match.Groups["annotation"].Value.TrimStart();
            conditional |= annotation.Length > 0 && annotation[0] is '<' or '>' or '=';
            return "";
        }).ToLowerInvariant();
        string[] sections = tokens.Split(';');
        if (conditional || sections.Length > 4) return CalendarSections.None;

        // Excel uses section one for positive numbers and section three for zero when present.
        static bool HasDateTokens(string section) => section.Contains('y') || section.Contains('d');
        var positive = HasDateTokens(sections[0]) ? CalendarSections.Positive : CalendarSections.None;
        var zero = HasDateTokens(sections.Length >= 3 ? sections[2] : sections[0]) ? CalendarSections.Zero : CalendarSections.None;
        return positive | zero;
    }

    private static IEnumerable<RawRow> ReadRows(WorksheetPart worksheet, string[] sharedStrings, bool date1904,
        IReadOnlyDictionary<uint, CalendarSections> dateStyles)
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
                    cells.Add(column - 1, LimitCell(ReadCell(cell, sharedStrings, dateStyles)));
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

    private static RawCell ReadCell(Cell cell, string[] sharedStrings, IReadOnlyDictionary<uint, CalendarSections> dateStyles)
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
        if (type == CellValues.Date)
        {
            string[] formats = ["yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];
            return DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date) &&
                date.TimeOfDay == TimeSpan.Zero ? new(date.ToString(DateFormat, CultureInfo.InvariantCulture)) :
                new(value, Error: "Informe uma data do Excel sem horário ou use DD/MM/AAAA.");
        }
        if (type == CellValues.Error || type == CellValues.Boolean)
        {
            return new("", Error: "Informe um valor válido para esta coluna.");
        }
        return new(value, Numeric: type is null || type == CellValues.Number,
            CalendarSections: dateStyles.GetValueOrDefault(cell.StyleIndex?.Value ?? 0));
    }

    public static bool TryReadDate(string value, bool date1904, CalendarSections sections, out DateOnly date)
    {
        date = default;
        if (sections == CalendarSections.None || !SpreadsheetValues.TryExactExcelNumber(value, MaxDateSerialDigits, 0, out decimal serial) ||
            serial < 0 || (!date1904 && serial is 0 or ExcelLeapBugSerial) ||
            (sections & (serial == 0 ? CalendarSections.Zero : CalendarSections.Positive)) == CalendarSections.None)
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
