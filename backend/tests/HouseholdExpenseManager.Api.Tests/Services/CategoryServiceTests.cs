using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Category.Request;
using HouseholdExpenseManager.Api.DTOs.Category.Response;
using HouseholdExpenseManager.Api.Services;
using HouseholdExpenseManager.Api.Tests.Fixtures;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests.Services;

public sealed class CategoryServiceTests
{
    [Fact]
    public async Task Catalog_ShouldPreserveDisplayNameAndOrderByNormalizedName()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        CategoryService service = new(context);

        CategoryResponse transport = await service.CreateAsync(new CreateCategoryRequest("Transporte"), default);
        CategoryResponse food = await service.CreateAsync(new CreateCategoryRequest("  alimentação  "), default);

        Assert.Equal("alimentação", food.Name);
        Assert.True(food.Id > 0);
        Assert.Equal("ALIMENTAÇÃO", context.Categories.Single(category => category.Id == food.Id).NormalizedName);
        Assert.Equal(new[] { food, transport }, await service.GetAllAsync(default));
    }
}
