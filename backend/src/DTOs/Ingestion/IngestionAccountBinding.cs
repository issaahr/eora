using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.DTOs.Ingestion;

/// <summary>Vínculo resolvido de uma conta da origem para o Livro-caixa.</summary>
public sealed record IngestionAccountBinding(int AccountId, IngestionAccountKind Kind);
