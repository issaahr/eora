using HouseholdExpenseManager.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Configurations;

public sealed class SavingsGoalConfiguration : IEntityTypeConfiguration<SavingsGoal>
{
    internal const string CreationKeyIndexName = "IX_SavingsGoals_WorkspaceId_CreationKey";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SavingsGoal> builder)
    {
        builder.HasAlternateKey(goal => new { goal.WorkspaceId, goal.Id });
        builder.HasOne<PersonalWorkspace>().WithMany().HasForeignKey(goal => goal.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(goal => goal.Name).HasMaxLength(SavingsGoal.NameMaxLength);
        builder.Property(goal => goal.TargetAmount).HasPrecision(Transaction.AmountPrecision, Transaction.AmountScale);
        builder.Property(goal => goal.Version).IsConcurrencyToken();
        builder.Property(goal => goal.CreationRequestHash).HasMaxLength(64);
        builder.HasIndex(goal => new { goal.WorkspaceId, goal.CreationKey })
            .HasDatabaseName(CreationKeyIndexName).IsUnique().HasFilter(""" "CreationKey" IS NOT NULL """);
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_SavingsGoals_PositiveTarget", """ "TargetAmount" > 0 AND "TargetAmount" <> 'NaN'::numeric """));
    }
}
