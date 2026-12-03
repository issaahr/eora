using HouseholdExpenseManager.Api.Configuration;
using HouseholdExpenseManager.Api.Data.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed class PluggyConnection
{
    internal const int BankNameMaxLength = 100;
    public Guid ItemId { get; init; }
    public Guid SourceId { get; init; }
    public Guid WorkspaceId { get; init; }
    public string? ReferenceMap { get; set; }
    public Guid? CurrentItemId { get; set; }
    public BankConnectionProfile? Profile { get; set; }
    public string? InstitutionKey { get; set; }
    public bool InstitutionDeclared { get; set; }
    public int? ConnectorId { get; set; }
    public string? BankName { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? LastSuccessAt { get; set; }
    public DateTimeOffset? LastSignalAt { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public PluggySyncStatus Status { get; set; } = PluggySyncStatus.Pending;
    public int ConsecutiveFailures { get; set; }
}

internal enum PluggySyncStatus { Pending, Ready, Failed, ReauthorizationRequired, AwaitingReconciliation }

internal sealed class PluggyConnectAttempt
{
    public Guid Id { get; init; }
    public Guid WorkspaceId { get; init; }
    public BankConnectionProfile? Profile { get; init; }
    public Guid? TargetItemId { get; init; }
    public Guid? ObservedItemId { get; set; }
    public Guid? CompletedItemId { get; set; }
    public DateTimeOffset ExpiresAt { get; init; }
}

internal sealed class PluggyConnectAttemptConfiguration : IEntityTypeConfiguration<PluggyConnectAttempt>
{
    public void Configure(EntityTypeBuilder<PluggyConnectAttempt> builder)
    {
        builder.HasOne<PersonalWorkspace>().WithMany().HasForeignKey(attempt => attempt.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Property(attempt => attempt.Profile).HasConversion<string>().HasMaxLength(24);
        builder.HasIndex(attempt => attempt.ExpiresAt);
    }
}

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

internal sealed class PluggyItemAlias
{
    public Guid ItemId { get; init; }
    public Guid SourceId { get; init; }
}

internal sealed class PluggyItemAliasConfiguration : IEntityTypeConfiguration<PluggyItemAlias>
{
    public void Configure(EntityTypeBuilder<PluggyItemAlias> builder)
    {
        builder.HasKey(alias => alias.ItemId);
        builder.Property(alias => alias.ItemId).ValueGeneratedNever();
        builder.HasOne<PluggyConnection>().WithMany().HasForeignKey(alias => alias.SourceId)
            .HasPrincipalKey(connection => connection.SourceId);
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
        builder.HasIndex(connection => new { connection.WorkspaceId, connection.ConnectorId });
        builder.Property(connection => connection.Profile).HasConversion<string>().HasMaxLength(24);
        builder.Property(connection => connection.InstitutionKey).HasMaxLength(48);
        builder.HasIndex(connection => new { connection.WorkspaceId, connection.InstitutionKey }).IsUnique();
        builder.Property(connection => connection.BankName).HasMaxLength(PluggyConnection.BankNameMaxLength);
        builder.Property(connection => connection.Status).HasConversion<string>().HasMaxLength(32);
        builder.HasOne<IngestionSource>().WithMany()
            .HasForeignKey(connection => new { connection.WorkspaceId, connection.SourceId })
            .HasPrincipalKey(source => new { source.WorkspaceId, source.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
