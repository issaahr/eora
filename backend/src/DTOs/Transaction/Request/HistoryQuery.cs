using System.ComponentModel.DataAnnotations;
using HouseholdExpenseManager.Api.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HouseholdExpenseManager.Api.DTOs.Transaction.Request;

public sealed class HistoryQuery
{
    [BindRequired]
    public DateOnly Month { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;

    [Range(1, int.MaxValue)]
    public int? AccountId { get; init; }

    /// <summary>
    /// Tipo de lançamento a incluir no histórico.
    /// </summary>
    [EnumDataType(typeof(TransactionType))]
    public TransactionType? Type { get; init; }

    /// <summary>
    /// Identificador interno da categoria a filtrar.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int? CategoryId { get; init; }

    /// <summary>
    /// Inclui apenas lançamentos sem categoria. Use sem informar uma categoria específica.
    /// </summary>
    public bool Uncategorized { get; init; }
}
