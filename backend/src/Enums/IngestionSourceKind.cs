namespace HouseholdExpenseManager.Api.Enums;

/// <summary>Tipos de origem aceitos pelo fluxo interno de ingestão.</summary>
public enum IngestionSourceKind
{
    BankConnection = 1,
    SpreadsheetBatch = 2
}
