using HouseholdExpenseManager.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Configurations;

public sealed class ManualEntryReceiptConfiguration : IEntityTypeConfiguration<ManualEntryReceipt>
{
    public const string PrimaryKey = "PK_ManualEntryReceipts";

    public void Configure(EntityTypeBuilder<ManualEntryReceipt> builder)
    {
        builder.HasKey(receipt => receipt.Id).HasName(PrimaryKey);
        builder.Property(receipt => receipt.Id).ValueGeneratedNever();
        builder.Property(receipt => receipt.RequestHash).HasMaxLength(64);
        builder.HasOne(receipt => receipt.Transaction)
            .WithMany()
            .HasForeignKey(receipt => receipt.TransactionId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
