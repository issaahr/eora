using HouseholdExpenseManager.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Configurations;

/// <summary>
/// Mapeia o catálogo de categorias e garante a unicidade dos nomes normalizados.
/// </summary>
public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    internal const string UniqueNameIndex = "IX_Categories_NormalizedName";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.Property(category => category.Name)
            .IsRequired()
            .HasMaxLength(Category.NameMaxLength);

        builder.Property(category => category.NormalizedName).IsRequired();

        builder.HasAlternateKey(category => new { category.WorkspaceId, category.Id });
        builder.HasOne<PersonalWorkspace>().WithMany().HasForeignKey(category => category.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(category => new { category.WorkspaceId, category.NormalizedName })
            .IsUnique()
            .HasDatabaseName(UniqueNameIndex);
    }
}
