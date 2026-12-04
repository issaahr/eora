using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Eora.Api.Entities;
using Eora.Api.Enums;

namespace Eora.Api.Data.Configurations;

/// <summary>
/// Mapeamento da entidade Transaction para a tabela do banco.
/// </summary>
public sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.Property(t => t.Id);
        builder.Property(t => t.IsStricken).HasDefaultValue(false);
        builder.HasIndex(t => new { t.Id, t.IsStricken }).IsUnique();
        builder.Property(t => t.Version).IsRowVersion();
        builder.Property(t => t.BillingForecastEvidence).HasConversion<string>().HasMaxLength(32);

        builder.Property(t => t.Description)
            .IsRequired()
            .HasMaxLength(Transaction.DescriptionMaxLength);

        // Define precisão para valores monetários:
        // até 18 dígitos no total e 2 casas decimais. Para evitar truncamento ou arredondamento inesperado ao salvar no banco.
        builder.Property(t => t.Amount)
            .IsRequired()
            .HasPrecision(Transaction.AmountPrecision, Transaction.AmountScale);

        // Persiste o enum como texto para melhorar legibilidade
        // dos dados diretamente no banco.
        builder.Property(t => t.Type)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.HasOne(t => t.Account)
            .WithMany()
            .HasForeignKey(t => new { t.WorkspaceId, t.AccountId })
            .HasPrincipalKey(account => new { account.WorkspaceId, account.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.DestinationAccount)
            .WithMany()
            .HasForeignKey(t => new { t.WorkspaceId, t.DestinationAccountId })
            .HasPrincipalKey(account => new { account.WorkspaceId, account.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(t => t.Origin)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.HasOne(t => t.Category)
            .WithMany()
            .HasForeignKey(t => new { t.WorkspaceId, t.CategoryId })
            .HasPrincipalKey(category => new { category.WorkspaceId, category.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => new { t.WorkspaceId, t.TransactionDate, t.Id });
        builder.HasIndex(t => new { t.WorkspaceId, t.Id }).IsUnique();
        builder.HasIndex(t => new { t.WorkspaceId, t.Id, t.Type }).IsUnique();
        builder.HasIndex(t => new { t.WorkspaceId, t.BillingDueDate })
            .HasFilter("\"BillingDueDate\" IS NOT NULL");
        builder.HasIndex(t => new { t.WorkspaceId, t.ReviewedBillingMonth })
            .HasFilter("\"ReviewedBillingMonth\" IS NOT NULL");
        builder.HasIndex(t => new { t.WorkspaceId, t.BillingForecastMonth })
            .HasFilter("\"BillingForecastMonth\" IS NOT NULL");
        builder.ToTable(table => table.HasCheckConstraint("CK_Transactions_BillingMonths",
            "(\"ReviewedBillingMonth\" IS NULL OR EXTRACT(DAY FROM \"ReviewedBillingMonth\") = 1) AND " +
            "(\"BillingForecastMonth\" IS NULL OR EXTRACT(DAY FROM \"BillingForecastMonth\") = 1) AND " +
            "((\"ReviewedBillingMonth\" IS NULL AND \"BillingForecastMonth\" IS NULL) OR " +
            $"(\"AccountId\" IS NOT NULL AND \"Type\" = '{TransactionType.Expense}'))"));

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Transactions_BillingDueDate",
            "\"BillingDueDate\" IS NULL OR (\"AccountId\" IS NOT NULL AND \"Type\" = 'Expense')"
        ));

        // Os registros do desafio ficam separados do histórico por conta.
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Transactions_OwnerAndDate",
            "(\"PersonId\" IS NOT NULL AND \"AccountId\" IS NULL AND \"TransactionDate\" IS NULL AND \"WorkspaceId\" IS NULL AND \"CategoryId\" IS NULL) " +
            "OR (\"PersonId\" IS NULL AND \"AccountId\" IS NOT NULL AND \"TransactionDate\" IS NOT NULL AND \"WorkspaceId\" IS NOT NULL)"
        ));


        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Transactions_TransferDestination",
            "(\"Type\" = 'Transfer' AND \"AccountId\" IS NOT NULL AND \"DestinationAccountId\" IS NOT NULL " +
            "AND \"AccountId\" <> \"DestinationAccountId\") " +
            "OR (\"Type\" <> 'Transfer' AND \"DestinationAccountId\" IS NULL)"
        ));

        builder.Property(t => t.CreatedAt)
            .IsRequired();
    }
}
