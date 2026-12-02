namespace HouseholdExpenseManager.Api.Enums;

/// <summary>Tipo da conta interna usado no Livro-caixa e nos vínculos de ingestão.</summary>
public enum IngestionAccountKind
{
    Unclassified = 0,
    BankAccount = 1,
    CreditCard = 2
}
