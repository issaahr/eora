using HouseholdExpenseManager.Api.Data.Ingestion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed class PluggyConnection
{
    public Guid ItemId { get; init; }
    public Guid SourceId { get; init; }
    public Guid WorkspaceId { get; init; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? LastSuccessAt { get; set; }
    public DateTimeOffset? LastSignalAt { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public PluggySyncStatus Status { get; set; } = PluggySyncStatus.Pending;
    public int ConsecutiveFailures { get; set; }
}

internal enum PluggySyncStatus { Pending, Ready, Failed, ReauthorizationRequired }

internal sealed class PluggyEventReceipt
{
    public Guid ItemId { get; init; }
    public Guid EventId { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
}

internal sealed class PluggyEventReceiptConfiguration : IEntityTypeConfiguration<PluggyEventReceipt>
{
    public void Configure(EntityTypeBuilder<PluggyEventReceipt> builder)
    {
        builder.ToTable("PluggyEventReceipts");
        builder.HasKey(receipt => new { receipt.ItemId, receipt.EventId });
        builder.HasIndex(receipt => receipt.ReceivedAt);
        builder.HasOne<PluggyConnection>().WithMany().HasForeignKey(receipt => receipt.ItemId);
    }
}

internal sealed class PluggyConnectionConfiguration : IEntityTypeConfiguration<PluggyConnection>
{
    public void Configure(EntityTypeBuilder<PluggyConnection> builder)
    {
        builder.HasKey(connection => connection.ItemId);
        builder.Property(connection => connection.ItemId).ValueGeneratedNever();
        builder.HasIndex(connection => connection.SourceId).IsUnique();
        builder.HasIndex(connection => connection.NextAttemptAt);
        builder.Property(connection => connection.Status).HasConversion<string>().HasMaxLength(32);
        builder.HasOne<IngestionSource>().WithMany()
            .HasForeignKey(connection => new { connection.WorkspaceId, connection.SourceId })
            .HasPrincipalKey(source => new { source.WorkspaceId, source.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
