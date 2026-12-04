using Eora.Api.Entities;
using Eora.Api.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Eora.Api.Data.Configurations;

public sealed class SavingsContributionConfiguration : IEntityTypeConfiguration<SavingsContribution>
{
    internal const string PrimaryKeyName = "PK_SavingsContributions";
    internal const string TransferForeignKeyName = "FK_SavingsContributions_Transactions_TransferId";
    internal const string OwnTransferForeignKeyName = "FK_SavingsContributions_Transactions_OwnTransfer";
    internal const string VisibleTransferForeignKey = "FK_SavingsContributions_VisibleTransfer";
    internal const string TransferIndexName = "IX_SavingsContributions_WorkspaceId_TransferId";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SavingsContribution> builder)
    {
        builder.HasKey(contribution => new { contribution.WorkspaceId, contribution.GoalId, contribution.Id })
            .HasName(PrimaryKeyName);
        builder.HasOne<SavingsGoal>().WithMany(goal => goal.Contributions)
            .HasForeignKey(contribution => new { contribution.WorkspaceId, contribution.GoalId })
            .HasPrincipalKey(goal => new { goal.WorkspaceId, goal.Id }).OnDelete(DeleteBehavior.Restrict);
        // The migration enforces workspace and transfer type through a separate database index.
        // An EF alternate key including workspace would exclude legacy transactions with no workspace.
        builder.HasOne(contribution => contribution.Transfer).WithMany()
            .HasForeignKey(contribution => contribution.TransferId)
            .HasConstraintName(TransferForeignKeyName).OnDelete(DeleteBehavior.ClientNoAction);
        builder.HasIndex(contribution => new { contribution.WorkspaceId, contribution.TransferId })
            .HasDatabaseName(TransferIndexName).IsUnique().HasFilter(""" "TransferId" IS NOT NULL """);
        builder.Property(contribution => contribution.Amount).HasPrecision(Transaction.AmountPrecision, Transaction.AmountScale);
        builder.Property(contribution => contribution.Version).IsConcurrencyToken();
        // A chave estrangeira na migration fixa o vínculo em uma transferência visível, inclusive sob concorrência.
        builder.Property<bool>("TransferIsStricken").HasDefaultValue(false);
        builder.ToTable(table => table.HasCheckConstraint("CK_SavingsContributions_VisibleTransfer", """NOT "TransferIsStricken" """));
        builder.Property<string>("TransferType").HasMaxLength(50).IsRequired()
            .HasDefaultValue(nameof(TransactionType.Transfer));
        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_SavingsContributions_PositiveAmount", """ "Amount" > 0 AND "Amount" <> 'NaN'::numeric """);
            table.HasCheckConstraint(
                "CK_SavingsContributions_CancelledWithoutTransfer", """ "CancelledAt" IS NULL OR "TransferId" IS NULL """);
            table.HasCheckConstraint(
                "CK_SavingsContributions_TransferType", $""" "TransferType" = '{nameof(TransactionType.Transfer)}' """);
        });
    }
}
