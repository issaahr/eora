using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Ingestion;

internal sealed class ImportBatchConfiguration :
    IEntityTypeConfiguration<ImportBatch>, IEntityTypeConfiguration<ImportBatchItem>
{
    public void Configure(EntityTypeBuilder<ImportBatch> builder)
    {
        builder.HasKey(batch => new { batch.WorkspaceId, batch.Id });
        builder.Property(batch => batch.ObservationOrder).UseIdentityAlwaysColumn();
        builder.HasIndex(batch => new { batch.WorkspaceId, batch.CreatedAt, batch.Id });
        builder.HasIndex(batch => new { batch.WorkspaceId, batch.SpreadsheetKey }).IsUnique();
        builder.HasOne<IngestionSource>().WithMany()
            .HasForeignKey(batch => new { batch.WorkspaceId, batch.SourceId })
            .HasPrincipalKey(source => new { source.WorkspaceId, source.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ImportBatchItem> builder)
    {
        builder.HasKey(item => new { item.WorkspaceId, item.BatchId, item.Number });
        builder.HasOne(item => item.Batch).WithMany(batch => batch.Items)
            .HasForeignKey(item => new { item.WorkspaceId, item.BatchId });
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.Reason).HasConversion<string>().HasMaxLength(32);
        builder.ToTable(table => table.HasCheckConstraint("CK_ImportBatchItems_Status",
            $"\"Status\" IN ({string.Join(", ", Enum.GetNames<ImportItemStatus>().Select(name => $"'{name}'"))})"));
    }
}
