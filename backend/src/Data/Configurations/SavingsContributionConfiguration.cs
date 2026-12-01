using HouseholdExpenseManager.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Configurations;

public sealed class SavingsContributionConfiguration : IEntityTypeConfiguration<SavingsContribution>
{
    internal const string PrimaryKeyName = "PK_SavingsContributions";
    internal const string TransferForeignKeyName = "FK_SavingsContributions_Transactions_TransferId";
    internal const string TransferWorkspaceForeignKeyName = "FK_SavingsContributions_Transactions_WorkspaceId_TransferId";
    internal const string TransferIndexName = "IX_SavingsContributions_WorkspaceId_TransferId";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SavingsContribution> builder)
    {
        builder.HasKey(contribution => new { contribution.WorkspaceId, contribution.GoalId, contribution.Id })
            .HasName(PrimaryKeyName);
        builder.HasOne<SavingsGoal>().WithMany(goal => goal.Contributions)
            .HasForeignKey(contribution => new { contribution.WorkspaceId, contribution.GoalId })
            .HasPrincipalKey(goal => new { goal.WorkspaceId, goal.Id }).OnDelete(DeleteBehavior.Restrict);
        // A migration also enforces the workspace via the existing unique ledger index.
        // Mapping that index as an EF alternate key would exclude legacy transactions with no workspace.
        builder.HasOne(contribution => contribution.Transfer).WithMany()
            .HasForeignKey(contribution => contribution.TransferId)
            .HasConstraintName(TransferForeignKeyName).OnDelete(DeleteBehavior.ClientNoAction);
        builder.HasIndex(contribution => new { contribution.WorkspaceId, contribution.TransferId })
            .HasDatabaseName(TransferIndexName).IsUnique().HasFilter(""" "TransferId" IS NOT NULL """);
        builder.Property(contribution => contribution.Amount).HasPrecision(Transaction.AmountPrecision, Transaction.AmountScale);
        builder.Property(contribution => contribution.Version).IsConcurrencyToken();
        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_SavingsContributions_PositiveAmount", """ "Amount" > 0 AND "Amount" <> 'NaN'::numeric """);
            table.HasCheckConstraint(
                "CK_SavingsContributions_CancelledWithoutTransfer", """ "CancelledAt" IS NULL OR "TransferId" IS NULL """);
        });
    }
}
