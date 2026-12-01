using HouseholdExpenseManager.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Configurations;

/// <summary>Garante um único teto por categoria e impede vínculos entre espaços.</summary>
public sealed class CategoryLimitConfiguration : IEntityTypeConfiguration<CategoryLimit>
{
    internal const string PrimaryKeyName = "PK_CategoryLimits";
    internal const string CategoryForeignKeyName = "FK_CategoryLimits_Categories_WorkspaceId_CategoryId";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CategoryLimit> builder)
    {
        builder.HasKey(limit => new { limit.WorkspaceId, limit.CategoryId }).HasName(PrimaryKeyName);
        builder.HasOne(limit => limit.Category).WithMany()
            .HasForeignKey(limit => new { limit.WorkspaceId, limit.CategoryId })
            .HasPrincipalKey(category => new { category.WorkspaceId, category.Id })
            .HasConstraintName(CategoryForeignKeyName)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(limit => limit.Version).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
        builder.Property(limit => limit.Amount).HasPrecision(CategoryLimit.AmountPrecision, CategoryLimit.AmountScale);
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_CategoryLimits_PositiveAmount", """ "Amount" > 0 AND "Amount" <> 'NaN'::numeric """));
    }
}
