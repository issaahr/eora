using Microsoft.EntityFrameworkCore;
using Eora.Api.Data.Ingestion;
using Eora.Api.Entities;
using Eora.Api.Entities.Ingestion;
using Eora.Api.Security;
using Eora.Api.Adapters.Pluggy;

namespace Eora.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, WorkspaceScope workspace) : DbContext(options)
{
    public DbSet<BrowserSession> BrowserSessions => Set<BrowserSession>();
    public DbSet<EoraUser> Users => Set<EoraUser>();
    public DbSet<PersonalWorkspace> PersonalWorkspaces => Set<PersonalWorkspace>();
    public DbSet<Person> People => Set<Person>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<CategoryLimit> CategoryLimits => Set<CategoryLimit>();
    public DbSet<SavingsGoal> SavingsGoals => Set<SavingsGoal>();
    public DbSet<SavingsContribution> SavingsContributions => Set<SavingsContribution>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<ManualEntryReceipt> ManualEntryReceipts => Set<ManualEntryReceipt>();
    internal DbSet<IngestionSource> IngestionSources => Set<IngestionSource>();
    internal DbSet<PluggyConnection> PluggyConnections => Set<PluggyConnection>();
    internal DbSet<PluggyConnectAttempt> PluggyConnectAttempts => Set<PluggyConnectAttempt>();
    internal DbSet<IngestionAccountLink> IngestionAccountLinks => Set<IngestionAccountLink>();
    internal DbSet<IngestionMovementReference> IngestionMovementReferences => Set<IngestionMovementReference>();
    internal DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    internal DbSet<ImportBatchItem> ImportBatchItems => Set<ImportBatchItem>();
    internal DbSet<CardMonthDecision> CardMonthDecisions => Set<CardMonthDecision>();

    public Guid WorkspaceId => workspace.RequireId();
    public IQueryable<Account> PersonalAccounts => Accounts.Where(account => account.WorkspaceId == WorkspaceId);
    public IQueryable<Category> PersonalCategories => Categories.Where(category => category.WorkspaceId == WorkspaceId);
    public IQueryable<CategoryLimit> PersonalCategoryLimits => CategoryLimits.Where(limit => limit.WorkspaceId == WorkspaceId);
    public IQueryable<SavingsGoal> PersonalSavingsGoals => SavingsGoals.Where(goal => goal.WorkspaceId == WorkspaceId);
    public IQueryable<SavingsContribution> PersonalSavingsContributions =>
        SavingsContributions.Where(contribution => contribution.WorkspaceId == WorkspaceId);
    internal IQueryable<Transaction> WorkspaceTransactions => Transactions.Where(t => t.WorkspaceId == WorkspaceId);
    public IQueryable<Transaction> PersonalTransactions => WorkspaceTransactions.Where(t => !t.IsStricken);
    public IQueryable<ManualEntryReceipt> PersonalReceipts => ManualEntryReceipts.Where(receipt => receipt.WorkspaceId == WorkspaceId);

    internal IQueryable<int?> BankLinkedEntryIds =>
        from reference in IngestionMovementReferences
        join source in IngestionSources on new { reference.WorkspaceId, Id = reference.SourceId } equals new { source.WorkspaceId, source.Id }
        where reference.WorkspaceId == WorkspaceId && source.Kind == Enums.IngestionSourceKind.BankConnection
        select reference.TransactionId;

    // A conciliação e a alteração manual consultam os vínculos sob o mesmo bloqueio.
    internal Task LockWorkspaceAsync(CancellationToken token) =>
        Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT "Id" FROM "PersonalWorkspaces" WHERE "Id" = {WorkspaceId} FOR NO KEY UPDATE""", token);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
