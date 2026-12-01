using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Rules;

namespace HouseholdExpenseManager.Api.Adapters.Spreadsheets;

public sealed record SpreadsheetRow(int Number, IReadOnlyDictionary<string, string> Cells,
    IReadOnlyDictionary<string, string> Errors, DateOnly? MovementDate, decimal? Amount, string Description,
    IngestionDirection? Direction, string AccountLabel, DateOnly? BillingDueDate, IngestionOperationHint? OperationHint);

public sealed record SpreadsheetTable(IReadOnlyList<string> Sheets, string? Sheet,
    bool HasAccountColumn, IReadOnlyList<SpreadsheetRow> Rows, bool Incomplete = false);

/// <summary>Lê a entrada tabular da HEM-15, preservando números de linha e erros de células.</summary>
public sealed class SpreadsheetReader
{
    public const int MaxFileBytes = 60 * 1024;
    private const int MaxCellCharacters = Transaction.DescriptionMaxLength;
    private const int DisplaySampleCharacters = 80;
    private const int MaxPreviewCellCharacters = 24 * 1024;
    public const string Date = "data";
    public const string Amount = "valor";
    public const string Description = "descricao";
    public const string Type = "tipo";
    public const string Account = "conta";
    public const string DueDate = "vencimento_fatura";
    public const string Operation = "operacao";
    public const string Line = "linha";
    internal const string DateFormat = "dd/MM/yyyy";
    internal const string Debit = "debito";
    internal const string Credit = "credito";
    internal const string BillPayment = "pagamento_fatura";
    internal const char CsvSeparator = ';';

    private static readonly string[] RequiredColumns = [Date, Amount, Description, Type];
    private static readonly HashSet<string> Columns = [.. RequiredColumns, Account, DueDate, Operation];

    /// <summary>Lê um CSV ou a aba selecionada de um XLSX.</summary>
    /// <param name="file">Conteúdo completo, já limitado durante a leitura do upload.</param>
    /// <param name="extension">Extensão declarada do arquivo.</param>
    /// <param name="sheet">Nome exato da aba, quando selecionada.</param>
    /// <returns>Abas disponíveis e, quando resolvida a escolha, as linhas da tabela.</returns>
    public SpreadsheetTable Read(byte[] file, string extension, string? sheet)
    {
        if (file.Length is 0 or > MaxFileBytes)
        {
            throw new BusinessException($"Envie um arquivo de até {MaxFileBytes / 1024} KiB com dados.");
        }

        using var stream = new MemoryStream(file, writable: false);
        return extension.ToLowerInvariant() switch
        {
            ".csv" when sheet is null => ReadCsv(stream),
            ".xlsx" => ExcelSpreadsheetReader.Read(stream, sheet),
            ".csv" => throw new BusinessException("Arquivos CSV não têm abas."),
            _ => throw new BusinessException("Selecione um arquivo CSV ou XLSX.")
        };
    }

    internal static SpreadsheetTable ReadTable(IReadOnlyList<string> sheets, string? sheet,
        IEnumerable<RawRow> records)
    {
        using var rows = records.GetEnumerator();
        if (!rows.MoveNext() || rows.Current.Malformed || rows.Current.Cells.Values.Any(cell => cell.Error is not null))
        {
            throw new BusinessException("A primeira linha deve conter os cabeçalhos da planilha.");
        }

        RawRow header = rows.Current;
        var columns = header.Cells.Where(cell => Columns.Contains(NormalizeHeader(cell.Value.Text)))
            .ToDictionary(cell => cell.Key, cell => NormalizeHeader(cell.Value.Text));
        if (!RequiredColumns.All(columns.Values.Contains) || columns.Values.Distinct().Count() != columns.Count)
        {
            throw new BusinessException($"Informe os cabeçalhos obrigatórios, uma vez cada: {string.Join(", ", RequiredColumns)}.");
        }

        List<SpreadsheetRow> result = [];
        int previewCharacters = 0;
        bool incomplete = false;
        while (rows.MoveNext())
        {
            RawRow row = rows.Current;
            if (!row.Malformed && row.Cells.Values.All(cell => string.IsNullOrWhiteSpace(cell.Text) && cell.Error is null))
            {
                continue;
            }

            if (result.Count == ImportBatchRules.MaxMovements)
            {
                throw new BusinessException($"Importe até {ImportBatchRules.MaxMovements} linhas por lote.");
            }

            Dictionary<string, string> cells = [];
            Dictionary<string, string> errors = [];
            if (row.Malformed || row.Cells.Keys.Any(column => !header.Cells.ContainsKey(column)))
            {
                errors[Line] = "Confira as aspas e as colunas desta linha.";
            }
            incomplete |= row.Incomplete;

            foreach (var (index, name) in columns)
            {
                if (!row.Cells.TryGetValue(index, out var cell))
                {
                    continue;
                }

                cells[name] = cell.Text.Trim();
                previewCharacters += cells[name].Length;
                if (previewCharacters > MaxPreviewCellCharacters)
                {
                    throw new BusinessException("A prévia excede o limite de conteúdo. Divida os movimentos em arquivos menores.");
                }
                if (cell.Error is { } error)
                {
                    errors[name] = error;
                }
                else if (cell.Numeric && name is Date or DueDate)
                {
                    if (ExcelSpreadsheetReader.TryReadDate(cell.Text, row.Date1904, cell.CalendarSections, out DateOnly date))
                    {
                        cells[name] = date.ToString(DateFormat, CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        errors[name] = "Informe uma data do Excel sem horário ou use DD/MM/AAAA.";
                    }
                }
                else if (cell.Numeric && name == Amount)
                {
                    if (SpreadsheetValues.TryExcelAmount(cell.Text, out decimal amount))
                    {
                        cells[name] = amount.ToString(SpreadsheetValues.Brazilian);
                    }
                    else
                    {
                        errors[name] = "Informe um valor decimal com a precisão do Livro-caixa.";
                    }
                }
            }
            result.Add(Translate(row.Number, cells, errors));
        }

        return new(sheets, sheet, columns.Values.Contains(Account), result, incomplete);
    }

    private static SpreadsheetTable ReadCsv(Stream stream)
    {
        try
        {
            using var reader = new StreamReader(stream, new UTF8Encoding(true, true), detectEncodingFromByteOrderMarks: false);
            return ReadTable([], null, CsvRows(reader));
        }
        catch (DecoderFallbackException)
        {
            throw new BusinessException("Salve o arquivo CSV com codificação UTF-8.");
        }
    }

    private static IEnumerable<RawRow> CsvRows(TextReader reader)
    {
        bool malformed = false;
        using var parser = new CsvParser(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = CsvSeparator.ToString(),
            IgnoreBlankLines = false,
            ExceptionMessagesContainRawData = false,
            BadDataFound = _ => malformed = true
        });

        int number = 1;
        while (parser.Read())
        {
            string[] fields = parser.Record ?? [];
            bool incomplete = (malformed || parser.RawRecord.Contains('"')) && HasOpenQuotedField(parser.RawRecord);
            if (malformed || incomplete)
            {
                yield return new(number, new Dictionary<int, RawCell>(), Malformed: true, Incomplete: incomplete);
                if (incomplete) yield break;
            }
            else if (fields.Any(field => !string.IsNullOrWhiteSpace(field)))
            {
                yield return new(number, fields.Select((text, index) => (text, index))
                    .ToDictionary(field => field.index, field => LimitCell(new RawCell(field.text))));
            }
            malformed = false;
            number = parser.RawRow + 1;
        }
    }

    private static bool HasOpenQuotedField(string record)
    {
        bool open = false;
        bool atStart = true;
        for (int index = 0; index < record.Length; index++)
        {
            char current = record[index];
            if (open && current == '"')
            {
                if (index + 1 < record.Length && record[index + 1] == '"') index++;
                else open = false;
            }
            else if (!open)
            {
                open = atStart && current == '"';
                atStart = current == CsvSeparator;
            }
        }
        return open;
    }

    private static string NormalizeHeader(string header) => header.Trim().ToLowerInvariant();

    internal static RawCell LimitCell(RawCell cell)
    {
        if (cell.Text.Length <= MaxCellCharacters) return cell;
        int end = DisplaySampleCharacters;
        if (char.IsHighSurrogate(cell.Text[end - 1])) end--;
        return new(cell.Text[..end] + "…", Error: $"Limite o conteúdo da célula a {MaxCellCharacters} caracteres.");
    }

    private static SpreadsheetRow Translate(int number, Dictionary<string, string> cells, Dictionary<string, string> errors)
    {
        string Value(string field) => cells.GetValueOrDefault(field) ?? "";
        DateOnly? movementDate = ParseDate(Date, required: true);
        DateOnly? due = ParseDate(DueDate, required: false);
        decimal? amount = null;
        if (!errors.ContainsKey(Amount))
        {
            if (SpreadsheetValues.TryAmount(Value(Amount), out decimal value)) amount = value;
            else errors[Amount] = $"Informe um valor em reais com até {Transaction.AmountScale} casas decimais significativas.";
        }
        IngestionDirection? direction = SpreadsheetValues.Direction(Value(Type));
        if (direction is null) errors.TryAdd(Type, "Use debito ou credito.");

        string operation = Value(Operation);
        IngestionOperationHint? hint = null;
        if (string.Equals(operation, BillPayment, StringComparison.OrdinalIgnoreCase)) hint = IngestionOperationHint.CardBillPayment;
        else if (operation.Length > 0) errors.TryAdd(Operation, "Use pagamento_fatura ou deixe o campo vazio.");

        return new(number, cells, errors, movementDate, amount, Value(Description), direction, Value(Account), due, hint);

        DateOnly? ParseDate(string field, bool required)
        {
            string value = Value(field);
            if (errors.ContainsKey(field) || (!required && value.Length == 0)) return null;
            if (SpreadsheetValues.TryDate(value, out DateOnly date)) return date;
            errors[field] = "Informe uma data válida em DD/MM/AAAA.";
            return null;
        }
    }

    internal sealed record RawRow(int Number, IReadOnlyDictionary<int, RawCell> Cells,
        bool Date1904 = false, bool Malformed = false, bool Incomplete = false);

    internal sealed record RawCell(string Text, bool Numeric = false, string? Error = null,
        ExcelSpreadsheetReader.CalendarSections CalendarSections = ExcelSpreadsheetReader.CalendarSections.None);
}
