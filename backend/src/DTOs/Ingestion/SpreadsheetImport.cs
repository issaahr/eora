using System.Text.Json.Serialization;
using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.DTOs.Ingestion;

public sealed record SpreadsheetUpload(IFormFile File, string? Sheet);
public sealed record SpreadsheetPreviewUpload(IFormFile File, string? Sheet, string Mapping);
public sealed record SpreadsheetConfirmationUpload(IFormFile File, string? Sheet, string Mapping, string PreviewToken);

[JsonConverter(typeof(JsonStringEnumConverter<SpreadsheetMappingMode>))]
public enum SpreadsheetMappingMode { SingleAccount = 1, AccountColumn = 2 }

public sealed record SpreadsheetAccountMapping(string? Label, int AccountId, IngestionAccountKind Kind);
public sealed record SpreadsheetMapping(SpreadsheetMappingMode Mode, IReadOnlyList<SpreadsheetAccountMapping> Accounts);

public sealed record SpreadsheetInspection(IReadOnlyList<string> Sheets, string? Sheet,
    bool HasAccountColumn, IReadOnlyList<string> AccountLabels, int RowCount);
public sealed record SpreadsheetRowPreview(int Number, IReadOnlyDictionary<string, string> Cells,
    IReadOnlyDictionary<string, string> Errors, string? AmountDecimal, string? AccountName, string? Warning);
public sealed record SpreadsheetPreview(IReadOnlyList<SpreadsheetRowPreview> Rows, int AcceptedCount, string? PreviewToken, bool Incomplete);
