using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.DTOs.Transaction.Request;

/// <summary>
/// Define a categoria de um lançamento. O campo é obrigatório e aceita nulo para limpar a categoria.
/// </summary>
public sealed record SetTransactionCategoryRequest([property: JsonRequired] int? CategoryId);
