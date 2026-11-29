using System.ComponentModel.DataAnnotations;

namespace HouseholdExpenseManager.Api.DTOs.Transaction.Request;

public sealed class TransactionPageQuery
{
    /// <summary>Número da página, começando em 1.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "Informe uma página a partir de 1.")]
    public int Page { get; init; } = 1;

    /// <summary>Quantidade máxima de lançamentos por resposta.</summary>
    [Range(1, 100, ErrorMessage = "Informe um tamanho de página entre 1 e 100.")]
    public int PageSize { get; init; } = 100;

    public int GetOffset() => (int)Math.Min((Page - 1L) * PageSize, int.MaxValue);
}
