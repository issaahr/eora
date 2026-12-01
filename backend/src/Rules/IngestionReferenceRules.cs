namespace HouseholdExpenseManager.Api.Rules;

/// <summary>Restrições das referências opacas recebidas dos adaptadores.</summary>
public static class IngestionReferenceRules
{
    public const int MaxExternalReferenceLength = 250;

    public static bool IsValid(string? reference) =>
        !string.IsNullOrWhiteSpace(reference) && reference.Length <= MaxExternalReferenceLength &&
        !reference.Contains('\0');
}
