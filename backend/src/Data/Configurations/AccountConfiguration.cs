using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Configurations;

/// <summary>
/// Define o mapeamento das contas no Entity Framework.
/// </summary>
public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable(table => table.HasCheckConstraint("CK_Accounts_Kind",
            $""" "Kind" IN ('{IngestionAccountKind.Unclassified}', '{IngestionAccountKind.BankAccount}', '{IngestionAccountKind.CreditCard}') """));
        builder.Property(account => account.Kind).HasConversion<string>().HasMaxLength(32)
            .HasDefaultValue(IngestionAccountKind.Unclassified).IsConcurrencyToken();
        builder.HasAlternateKey(account => new { account.WorkspaceId, account.Id });
        builder.HasOne<PersonalWorkspace>().WithMany().HasForeignKey(account => account.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(account => account.Name)
            .IsRequired()
            .HasMaxLength(Account.NameMaxLength);
    }
}
