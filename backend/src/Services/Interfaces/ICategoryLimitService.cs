using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Request;
using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Response;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

/// <summary>Gerencia os tetos mensais recorrentes do espaço pessoal.</summary>
public interface ICategoryLimitService
{
    /// <summary>Lista os limites do espaço ordenados pelo nome da categoria.</summary>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Limites recorrentes cadastrados no espaço.</returns>
    Task<IReadOnlyList<CategoryLimitResponse>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Consulta o limite recorrente de uma categoria do espaço.</summary>
    /// <param name="categoryId">Identificador interno da categoria.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Limite recorrente da categoria.</returns>
    Task<CategoryLimitResponse> GetAsync(int categoryId, CancellationToken cancellationToken);

    /// <summary>Cadastra o limite recorrente de uma categoria.</summary>
    /// <param name="request">Categoria do espaço e valor positivo do teto.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Limite recorrente cadastrado.</returns>
    Task<CategoryLimitResponse> CreateAsync(CreateCategoryLimitRequest request, CancellationToken cancellationToken);

    /// <summary>Altera o valor do teto recorrente de uma categoria.</summary>
    /// <param name="categoryId">Identificador interno da categoria.</param>
    /// <param name="request">Novo valor positivo do teto.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Limite recorrente atualizado.</returns>
    Task<CategoryLimitResponse> UpdateAsync(int categoryId, UpdateCategoryLimitRequest request, CancellationToken cancellationToken);

    /// <summary>Remove o limite recorrente da categoria.</summary>
    /// <param name="categoryId">Identificador interno da categoria.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Tarefa que termina quando a remoção é persistida.</returns>
    Task DeleteAsync(int categoryId, CancellationToken cancellationToken);
}
