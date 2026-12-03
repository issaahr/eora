using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Configurations;

internal sealed class CardMonthDecisionConfiguration : IEntityTypeConfiguration<CardMonthDecision>
{
    public void Configure(EntityTypeBuilder<CardMonthDecision> builder)
    {
        builder.HasOne<PersonalWorkspace>().WithMany().HasForeignKey(decision => decision.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(decision => new { decision.WorkspaceId, decision.TransactionId, decision.Id });
        builder.Property(decision => decision.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(decision => decision.SuggestionEvidence).HasConversion<string>().HasMaxLength(32);
    }
}
