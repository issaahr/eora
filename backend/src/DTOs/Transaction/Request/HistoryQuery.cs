using System.ComponentModel.DataAnnotations;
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
}
