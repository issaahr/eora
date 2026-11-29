using HouseholdExpenseManager.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdExpenseManager.Api.Data.Configurations;

internal sealed class EoraUserConfiguration : IEntityTypeConfiguration<EoraUser>
{
    public void Configure(EntityTypeBuilder<EoraUser> builder)
    {
        builder.Property(user => user.Username).HasMaxLength(100);
        builder.Property(user => user.NormalizedUsername).HasMaxLength(100);
        builder.Property(user => user.PasswordHash).HasMaxLength(512);
        builder.HasIndex(user => user.NormalizedUsername).IsUnique();
        builder.HasOne(user => user.Workspace).WithOne()
            .HasForeignKey<PersonalWorkspace>(workspace => workspace.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
