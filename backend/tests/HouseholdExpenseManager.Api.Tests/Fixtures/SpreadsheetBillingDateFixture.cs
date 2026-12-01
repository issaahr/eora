using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace HouseholdExpenseManager.Api.Tests.Fixtures;

internal static class SpreadsheetBillingDateFixture
{
    private const uint CustomFormatId = 164;

    public static byte[] Create(string formatCode, string serial, bool date1904 = false) =>
        Create([CustomFormatId], serial, date1904, formatCode);

    public static byte[] CreateForBuiltInFormats(params uint[] formatIds) => Create(formatIds, "47000", date1904: false);

    private static byte[] Create(uint[] formatIds, string serial, bool date1904, string? customFormat = null)
    {
        using var file = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(file, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            var styles = workbook.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = new();
            if (customFormat is not null)
            {
                styles.Stylesheet.NumberingFormats = new(new NumberingFormat { NumberFormatId = CustomFormatId, FormatCode = customFormat });
            }
            styles.Stylesheet.CellFormats = new(formatIds.Prepend(0u).Select(id => new CellFormat { NumberFormatId = id }));
            var worksheet = workbook.AddNewPart<WorksheetPart>();
            workbook.Workbook = new(new WorkbookProperties { Date1904 = date1904 },
                new Sheets(new Sheet { Id = workbook.GetIdOfPart(worksheet), SheetId = 1, Name = "Movimentos" }));
            var rows = new SheetData(new Row(Text("data"), Text("valor"), Text("descricao"), Text("tipo"), Text("vencimento_fatura")));
            for (int index = 0; index < formatIds.Length; index++)
            {
                rows.Append(new Row(Text("05/10/2026"), Text("50,25"), Text("Compra com vencimento numérico"), Text("debito"),
                    new Cell { CellValue = new(serial), StyleIndex = (uint)(index + 1) }));
            }
            rows.Append(new Row(Text("06/10/2026"), Text("8,40"), Text("Compra com vencimento em texto"), Text("debito"), Text("10/11/2026")));
            worksheet.Worksheet = new(rows);
        }
        return file.ToArray();
    }

    private static Cell Text(string value) => new(new InlineString(new DocumentFormat.OpenXml.Spreadsheet.Text(value)))
    {
        DataType = CellValues.InlineString
    };
}
