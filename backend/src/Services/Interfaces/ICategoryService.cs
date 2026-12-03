using Eora.Api.DTOs.Category.Request;
using Eora.Api.DTOs.Category.Response;
using Eora.Api.Exceptions;

namespace Eora.Api.Services.Interfaces;

/// <summary>
/// Define as operações de cadastro e consulta do catálogo interno de categorias.
/// </summary>
public interface ICategoryService
{
    /// <summary>
    /// Cadastra uma categoria com um nome único.
    /// </summary>
    /// <param name="request">Nome da categoria.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A categoria criada, com seu identificador interno.</returns>
    /// <exception cref="ConflictException">Já existe uma categoria com o mesmo nome normalizado.</exception>
    Task<CategoryResponse> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Lista as categorias do catálogo.
    /// </summary>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Categorias ordenadas pelo nome normalizado.</returns>
    Task<IReadOnlyList<CategoryResponse>> GetAllAsync(CancellationToken cancellationToken);
}
