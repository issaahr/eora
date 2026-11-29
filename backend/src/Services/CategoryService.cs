using System.Text;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Data.Configurations;
using HouseholdExpenseManager.Api.DTOs.Category.Request;
using HouseholdExpenseManager.Api.DTOs.Category.Response;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HouseholdExpenseManager.Api.Services;

/// <inheritdoc />
public sealed class CategoryService(AppDbContext context) : ICategoryService
{
    /// <inheritdoc />
    public async Task<CategoryResponse> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken)
    {
        string name = request.Name.Trim();
        Category category = new()
        {
            WorkspaceId = context.WorkspaceId,
            Name = name,
            NormalizedName = name.Normalize(NormalizationForm.FormC).ToUpperInvariant()
        };

        context.Categories.Add(category);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CategoryConfiguration.UniqueNameIndex
            })
        {
            context.Entry(category).State = EntityState.Detached;
            throw new ConflictException("Já existe uma categoria com esse nome.");
        }

        return new CategoryResponse(category.Id, category.Name);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CategoryResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await context.PersonalCategories
            .AsNoTracking()
            .OrderBy(category => category.NormalizedName)
            .Select(category => new CategoryResponse(category.Id, category.Name))
            .ToListAsync(cancellationToken);
    }
}
