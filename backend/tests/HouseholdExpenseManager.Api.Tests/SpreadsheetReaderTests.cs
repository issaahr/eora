using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using HouseholdExpenseManager.Api.Adapters.Spreadsheets;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Tests.Fixtures;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests;

public sealed class SpreadsheetReaderTests
{
    [Theory]
    [InlineData(".csv", null)]
    [InlineData(".xlsx", "Movimentos")]
    public void ReadsTheDownloadableSample(string extension, string? sheet)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "SpreadsheetSamples", $"modelo-importacao{extension}");
        var table = new SpreadsheetReader().Read(File.ReadAllBytes(path), extension, null);

        Assert.Equal(sheet, table.Sheet);
        Assert.True(table.HasAccountColumn);
        Assert.Equal(4, table.Rows.Count);
        Assert.All(table.Rows, row => Assert.Empty(row.Errors));
        Assert.Equal(2, table.Rows[0].Number);
        Assert.Equal("83,42", table.Rows[0].Cells[SpreadsheetReader.Amount]);
        Assert.Equal("05/10/2026", table.Rows[0].Cells[SpreadsheetReader.Date]);
        Assert.Equal("Cartão", table.Rows[2].Cells[SpreadsheetReader.Account]);
        Assert.Equal("10/11/2026", table.Rows[2].Cells[SpreadsheetReader.DueDate]);
        Assert.Equal(new DateOnly(2026, 10, 5), table.Rows[0].MovementDate);
        Assert.Equal(83.42m, table.Rows[0].Amount);
        Assert.Equal(new DateOnly(2026, 11, 10), table.Rows[2].BillingDueDate);
    }

    [Fact]
    public void CsvPreservesPhysicalLineAndQuotedFields()
    {
        byte[] file = Encoding.UTF8.GetBytes("data;valor;descricao;tipo\r\n05/10/2026;83,42;\"Mercado; loja A\r\nPedido 9\";debito\r\n\r\n06/10/2026;9,03;Reembolso;credito");

        var table = new SpreadsheetReader().Read(file, ".csv", null);

        Assert.Equal(2, table.Rows.Count);
        Assert.Equal("Mercado; loja A\r\nPedido 9", table.Rows[0].Cells[SpreadsheetReader.Description]);
        Assert.Equal(5, table.Rows[1].Number);
    }

    [Theory]
    [InlineData("\"Descrição\"x;debito", false, 3)]
    [InlineData("\"Descrição;debito", true, 2)]
    public void CsvDistinguishesRecoverableAndIncompleteRecords(string malformed, bool incomplete, int rows)
    {
        var file = Encoding.UTF8.GetBytes($"data;valor;descricao;tipo\n05/10/2026;8,42;Primeira;debito\n06/10/2026;2,30;{malformed}\n07/10/2026;4,52;Terceira;debito");
        var table = new SpreadsheetReader().Read(file, ".csv", null);

        Assert.Equal(incomplete, table.Incomplete);
        Assert.Equal(rows, table.Rows.Count);
        Assert.NotEmpty(table.Rows[1].Errors);
        if (!incomplete) Assert.Equal("Terceira", table.Rows[2].Cells[SpreadsheetReader.Description]);
    }

    [Fact]
    public void RejectsInvalidWorkbookAndDuplicateHeaders()
    {
        byte[] file = Encoding.UTF8.GetBytes("data;valor;descricao;tipo;valor");
        var reader = new SpreadsheetReader();

        Assert.Throws<BusinessException>(() => reader.Read(file, ".csv", null));
        Assert.Throws<BusinessException>(() => reader.Read(file, ".xlsx", null));
    }

    [Fact]
    public void PreviewLimitsCellSamplesAndTotalContent()
    {
        const string header = "data;valor;descricao;tipo";
        var reader = new SpreadsheetReader();
        byte[] file = Encoding.UTF8.GetBytes($"{header}\n05/10/2026;83,42;{new string('x', 300)};debito");
        var row = Assert.Single(reader.Read(file, ".csv", null).Rows);
        Assert.Contains("caracteres", row.Errors[SpreadsheetReader.Description]);
        Assert.True(row.Cells[SpreadsheetReader.Description].Length < 100);

        string line = $"05/10/2026;83,42;{new string('x', 250)};debito";
        byte[] large = Encoding.UTF8.GetBytes(header + "\n" + string.Join('\n', Enumerable.Repeat(line, 100)));
        Assert.Contains("Divida", Assert.Throws<BusinessException>(() => reader.Read(large, ".csv", null)).Message);
    }

    [Fact]
    public void ExcelBoundsSharedStringsBeforeReturningPreviewRows()
    {
        using var file = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(file, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            var strings = workbook.AddNewPart<SharedStringTablePart>();
            strings.SharedStringTable = new(new SharedStringItem(new Text(new string('x', 300))));
            var sheets = new Sheets();
            workbook.Workbook = new(sheets);
            var header = new Row(SpreadsheetCells("data", "valor", "descricao", "tipo"));
            Row Movement() => new(TextCell("05/10/2026"), TextCell("83,42"),
                new Cell { DataType = CellValues.SharedString, CellValue = new("0") }, TextCell("debito"));
            AppendSheet(workbook, sheets, "Movimentos", 1, SheetStateValues.Visible, header, Movement(), Movement());
        }

        var table = new SpreadsheetReader().Read(file.ToArray(), ".xlsx", null);
        Assert.Equal(2, table.Rows.Count);
        Assert.All(table.Rows, row =>
        {
            Assert.Contains(SpreadsheetReader.Description, row.Errors.Keys);
            Assert.True(row.Description.Length < 100);
        });
    }

    [Fact]
    public void ExcelOffersOnlyVisibleSheetsAndPreservesFormulaErrorsAndThe1904Calendar()
    {
        using var file = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(file, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            var styles = workbook.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = new(new NumberingFormats(new NumberingFormat { NumberFormatId = 164, FormatCode = "dd/mm/yyyy" }),
                new CellFormats(new CellFormat { NumberFormatId = 0 }, new CellFormat { NumberFormatId = 164 }));
            var sheets = new Sheets();
            workbook.Workbook = new(new WorkbookProperties { Date1904 = true }, sheets);
            AppendSheet(workbook, sheets, "Instruções", 1, SheetStateValues.Visible, new Row(new Cell()));
            AppendSheet(workbook, sheets, "Interna", 2, SheetStateValues.Hidden, new Row(new Cell()));
            AppendSheet(workbook, sheets, "Movimentos", 3, SheetStateValues.Visible,
                new Row(SpreadsheetCells("data", "valor", "descricao", "tipo")) { RowIndex = 1 },
                new Row(new Cell { CellValue = new("1"), StyleIndex = 1 }, new Cell { CellFormula = new("40+0.25"), CellValue = new("40.25") },
                    TextCell("Compra fictícia"), TextCell("debito")) { RowIndex = 4 },
                new Row(new Cell { CellValue = new("47000") }, new Cell { CellValue = new("50.250000000000000000000000000001") },
                    TextCell("Outro movimento fictício"), TextCell("debito")) { RowIndex = 5 },
                new Row(new Cell { DataType = CellValues.Date, CellValue = new("2026-10-05T00:00:00") },
                    new Cell { CellValue = new("5.025E+1") }, TextCell("Valor em notação científica"), TextCell("debito")));
        }

        var reader = new SpreadsheetReader();
        var inspection = reader.Read(file.ToArray(), ".xlsx", null);
        Assert.Equal(new[] { "Instruções", "Movimentos" }, inspection.Sheets);
        Assert.Null(inspection.Sheet);
        Assert.Empty(inspection.Rows);
        Assert.Throws<BusinessException>(() => reader.Read(file.ToArray(), ".xlsx", "Interna"));

        var table = reader.Read(file.ToArray(), ".xlsx", "Movimentos");
        var row = table.Rows[0];
        Assert.Equal(4, row.Number);
        Assert.Equal("02/01/1904", row.Cells[SpreadsheetReader.Date]);
        Assert.Contains("fórmula", row.Errors[SpreadsheetReader.Amount]);
        Assert.Contains(SpreadsheetReader.Date, table.Rows[1].Errors.Keys);
        Assert.Contains(SpreadsheetReader.Amount, table.Rows[1].Errors.Keys);
        Assert.Empty(table.Rows[2].Errors);
        Assert.Equal("05/10/2026", table.Rows[2].Cells[SpreadsheetReader.Date]);
        Assert.Equal("50,25", table.Rows[2].Cells[SpreadsheetReader.Amount]);
    }

    [Theory]
    [InlineData("0;dd/mm/yyyy", "47000", false, null)]
    [InlineData("dd/mm/yyyy;0", "47000", false, "04/09/2028")]
    [InlineData("dd/mm/yyyy\"; vencimento\";0", "47000", false, "04/09/2028")]
    [InlineData("[>50000]dd/mm/yyyy;0", "47000", false, null)]
    [InlineData("dd/mm/yyyy;0;0", "0", true, null)]
    [InlineData("0;0;dd/mm/yyyy", "0", true, "01/01/1904")]
    public void ExcelUsesOnlyTheActiveCalendarSection(string format, string serial, bool date1904, string? expected)
    {
        byte[] file = SpreadsheetBillingDateFixture.Create(format, serial, date1904);
        var table = new SpreadsheetReader().Read(file, ".xlsx", null);
        var numeric = table.Rows[0];
        if (expected is null)
        {
            Assert.Contains(SpreadsheetReader.DueDate, numeric.Errors.Keys);
            Assert.Null(numeric.BillingDueDate);
        }
        else
        {
            Assert.Empty(numeric.Errors);
            Assert.Equal(expected, numeric.Cells[SpreadsheetReader.DueDate]);
        }
        Assert.Equal(new DateOnly(2026, 11, 10), table.Rows[1].BillingDueDate);
        Assert.Empty(table.Rows[1].Errors);
    }

    [Theory]
    [InlineData(34u)]
    [InlineData(35u)]
    [InlineData(52u)]
    [InlineData(53u)]
    [InlineData(55u)]
    [InlineData(56u)]
    public void ExcelRejectsAmbiguousBuiltInFormatsForBillingDates(uint formatId)
    {
        var table = new SpreadsheetReader().Read(SpreadsheetBillingDateFixture.CreateForBuiltInFormats(formatId), ".xlsx", null);
        Assert.Contains(SpreadsheetReader.DueDate, table.Rows[0].Errors.Keys);
        Assert.Null(table.Rows[0].BillingDueDate);
        Assert.Equal(new DateOnly(2026, 11, 10), table.Rows[1].BillingDueDate);
        Assert.Empty(table.Rows[1].Errors);
    }

    [Theory]
    [InlineData(14u)]
    [InlineData(15u)]
    [InlineData(16u)]
    [InlineData(17u)]
    [InlineData(22u)]
    public void ExcelAcceptsStandardBuiltInCalendarFormats(uint formatId)
    {
        var table = new SpreadsheetReader().Read(SpreadsheetBillingDateFixture.CreateForBuiltInFormats(formatId), ".xlsx", null);
        Assert.Equal(new DateOnly(2028, 9, 4), table.Rows[0].BillingDueDate);
        Assert.Empty(table.Rows[0].Errors);
    }

    private static Cell TextCell(string value) => new(new InlineString(new Text(value))) { DataType = CellValues.InlineString };
    private static IEnumerable<Cell> SpreadsheetCells(params string[] values) => values.Select(TextCell);

    private static void AppendSheet(WorkbookPart workbook, Sheets sheets, string name, uint id, SheetStateValues state, params Row[] rows)
    {
        var worksheet = workbook.AddNewPart<WorksheetPart>();
        worksheet.Worksheet = new(new SheetData(rows));
        sheets.Append(new Sheet { Id = workbook.GetIdOfPart(worksheet), SheetId = id, Name = name, State = state });
    }
}
