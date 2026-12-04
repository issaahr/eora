using System.ComponentModel.DataAnnotations;
using Eora.Api.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Eora.Api.DTOs.Transaction.Request;

public sealed class HistoryQuery
{
    /// <summary>Consulta somente lançamentos riscados para permitir a restauração.</summary>
    public bool Stricken { get; init; }

    [BindRequired]
    public DateOnly Month { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Informe uma página a partir de 1.")]
    public int Page { get; init; } = 1;

    [Range(1, 100, ErrorMessage = "Informe um tamanho de página entre 1 e 100.")]
    public int PageSize { get; init; } = 20;

    [Range(1, int.MaxValue, ErrorMessage = "Informe uma conta válida.")]
    public int? AccountId { get; init; }

    /// <summary>
    /// Tipo de lançamento a incluir no histórico.
    /// </summary>
    [EnumDataType(typeof(TransactionType), ErrorMessage = "Informe um tipo de lançamento válido.")]
    public TransactionType? Type { get; init; }

    /// <summary>
    /// Identificador interno da categoria a filtrar.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = "Informe uma categoria válida.")]
    public int? CategoryId { get; init; }

    /// <summary>
    /// Inclui apenas lançamentos sem categoria. Use sem informar uma categoria específica.
    /// </summary>
    public bool Uncategorized { get; init; }

    /// <summary>
    /// Inclui apenas despesas importadas cuja classificação ainda não foi revisada manualmente.
    /// </summary>
    public bool PendingCategoryReview { get; init; }
}
