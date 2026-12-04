using Eora.Api.Configuration;
using Eora.Api.Data;
using Eora.Api.Entities;
using Eora.Api.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql;

namespace Eora.Api.Adapters.Pluggy;

internal sealed class PluggyPersonalAssignment
{
    public int Id { get; init; } = 1;
    public Guid WorkspaceId { get; init; }
}

internal sealed class PluggyPersonalAssignmentConfiguration : IEntityTypeConfiguration<PluggyPersonalAssignment>
{
    public void Configure(EntityTypeBuilder<PluggyPersonalAssignment> builder)
    {
        builder.ToTable("PluggyPersonalAssignments", table => table.HasCheckConstraint("CK_PluggyPersonalAssignments_Singleton", "\"Id\" = 1"));
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.HasOne<PersonalWorkspace>().WithMany().HasForeignKey(entry => entry.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal static class PluggyPersonalAccess
{
    internal static Task<bool> AllowsAsync(AppDbContext db, BankConnectionSettings settings, Guid workspaceId, CancellationToken token)
    {
        if (settings.Profile != BankConnectionProfile.MeuPluggy) return Task.FromResult(false);
        return db.Set<PluggyPersonalAssignment>().AnyAsync(entry => entry.WorkspaceId == workspaceId &&
            db.Users.Any(user => user.IsEnabled && user.Workspace.Id == entry.WorkspaceId), token);
    }

    internal static async Task<int> AssignAsync(AppDbContext db, BankConnectionSettings settings, string username)
    {
        string key = UserProvisioningCommand.NormalizeUsername(username);
        Guid? workspace = await db.Users.Where(user => user.IsEnabled && user.NormalizedUsername == key)
            .Select(user => (Guid?)user.Workspace.Id).SingleOrDefaultAsync();
        if (settings.Profile != BankConnectionProfile.MeuPluggy || workspace is null)
        {
            Console.Error.WriteLine("Habilite o perfil pessoal e informe um usuário ativo já provisionado.");
            return 1;
        }
        var assignments = db.Set<PluggyPersonalAssignment>();
        if (await assignments.AnyAsync(entry => entry.WorkspaceId == workspace)) return 0;
        if (await assignments.AnyAsync() || (!string.IsNullOrEmpty(settings.OwnerUsername) &&
            !string.Equals(settings.OwnerUsername, username.Trim(), StringComparison.OrdinalIgnoreCase)) ||
            await db.PluggyConnections.AnyAsync(c => c.Profile == BankConnectionProfile.MeuPluggy && c.WorkspaceId != workspace))
        {
            Console.Error.WriteLine("O vínculo administrativo conflita com o titular ou com uma origem existente.");
            return 1;
        }
        assignments.Add(new PluggyPersonalAssignment { WorkspaceId = workspace.Value });
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return await assignments.AnyAsync(entry => entry.WorkspaceId == workspace) ? 0 : 1;
        }
        Console.WriteLine("Espaço pessoal autorizado.");
        return 0;
    }
}
