using Eora.Api.Entities;
using Eora.Api.Entities.Ingestion;
using Eora.Api.Enums;
using Eora.Api.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Eora.Api.Data.Ingestion;

internal sealed class IngestionReferenceConfiguration :
    IEntityTypeConfiguration<IngestionSource>,
    IEntityTypeConfiguration<IngestionAccountLink>,
    IEntityTypeConfiguration<IngestionMovementReference>
{
    internal const string AccountLinkKey = "PK_IngestionAccountLinks";
    internal const string MovementReferenceKey = "PK_IngestionMovementReferences";
    private const int KindMaxLength = 32;

    public void Configure(EntityTypeBuilder<IngestionSource> builder)
    {
        builder.ToTable("IngestionSources", table => table.HasCheckConstraint(
            "CK_IngestionSources_Kind",
            $""" "Kind" IN ('{IngestionSourceKind.BankConnection}', '{IngestionSourceKind.SpreadsheetBatch}') """));
        builder.HasKey(source => source.Id);
        builder.Property(source => source.Id).ValueGeneratedNever();
        builder.HasAlternateKey(source => new { source.WorkspaceId, source.Id });
        builder.Property(source => source.Kind).HasConversion<string>().HasMaxLength(KindMaxLength);
        builder.HasOne<PersonalWorkspace>().WithMany().HasForeignKey(source => source.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<IngestionAccountLink> builder)
    {
        builder.ToTable("IngestionAccountLinks", table => table.HasCheckConstraint(
            "CK_IngestionAccountLinks_Kind",
            $""" "Kind" IN ('{IngestionAccountKind.Unclassified}', '{IngestionAccountKind.BankAccount}', '{IngestionAccountKind.CreditCard}') """));
        builder.Property(link => link.Kind)
            .HasConversion<string>().HasMaxLength(KindMaxLength)
            .HasDefaultValue(IngestionAccountKind.Unclassified).IsConcurrencyToken();
        builder.HasKey(link => new { link.WorkspaceId, link.SourceId, link.ExternalAccountRef }).HasName(AccountLinkKey);
        builder.Property(link => link.ExternalAccountRef).HasMaxLength(IngestionReferenceRules.MaxExternalReferenceLength);
        builder.HasOne<IngestionSource>().WithMany()
            .HasForeignKey(link => new { link.WorkspaceId, link.SourceId })
            .HasPrincipalKey(source => new { source.WorkspaceId, source.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany()
            .HasForeignKey(link => new { link.WorkspaceId, link.AccountId })
            .HasPrincipalKey(account => new { account.WorkspaceId, account.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<IngestionMovementReference> builder)
    {
        builder.ToTable("IngestionMovementReferences");
        builder.HasKey(reference => new
        {
            reference.WorkspaceId, reference.SourceId, reference.ExternalAccountRef, reference.ExternalMovementRef
        }).HasName(MovementReferenceKey);
        builder.Property(reference => reference.ExternalAccountRef)
            .HasMaxLength(IngestionReferenceRules.MaxExternalReferenceLength);
        builder.Property(reference => reference.ExternalMovementRef)
            .HasMaxLength(IngestionReferenceRules.MaxExternalReferenceLength);
        builder.Property(reference => reference.ReviewedOperation).HasConversion<string>().HasMaxLength(32);
        builder.Property(reference => reference.EditedSourceDescription).HasMaxLength(Transaction.DescriptionMaxLength);
        builder.Property(reference => reference.AppliedFingerprint).HasMaxLength(64);
        builder.HasIndex(reference => new { reference.WorkspaceId, reference.TransactionId });
        builder.ToTable(table => table.HasCheckConstraint("CK_IngestionMovementReferences_Applied",
            "\"TransactionId\" IS NULL OR \"AppliedFingerprint\" IS NOT NULL"));
        builder.HasOne<IngestionAccountLink>().WithMany()
            .HasForeignKey(reference => new { reference.WorkspaceId, reference.SourceId, reference.ExternalAccountRef })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
