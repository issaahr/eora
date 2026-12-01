using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace HouseholdExpenseManager.Api.Tests.Fixtures;

internal static class SpreadsheetBillingDateFixture
{
    public static byte[] Create(string formatCode, string serial, bool date1904 = false)
    {
        const uint customFormatId = 164;
        using var file = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(file, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            var styles = workbook.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = new(new NumberingFormats(new NumberingFormat { NumberFormatId = customFormatId, FormatCode = formatCode }),
                new CellFormats(new CellFormat { NumberFormatId = 0 }, new CellFormat { NumberFormatId = customFormatId }));
            var worksheet = workbook.AddNewPart<WorksheetPart>();
            workbook.Workbook = new(new WorkbookProperties { Date1904 = date1904 },
                new Sheets(new Sheet { Id = workbook.GetIdOfPart(worksheet), SheetId = 1, Name = "Movimentos" }));
            worksheet.Worksheet = new(new SheetData(
                new Row(Text("data"), Text("valor"), Text("descricao"), Text("tipo"), Text("vencimento_fatura")),
                new Row(Text("05/10/2026"), Text("50,25"), Text("Compra com vencimento numérico"), Text("debito"),
                    new Cell { CellValue = new(serial), StyleIndex = 1 }),
                new Row(Text("06/10/2026"), Text("8,40"), Text("Compra com vencimento em texto"), Text("debito"), Text("10/11/2026"))));
        }
        return file.ToArray();
    }

    private static Cell Text(string value) => new(new InlineString(new DocumentFormat.OpenXml.Spreadsheet.Text(value)))
    {
        DataType = CellValues.InlineString
    };
}
