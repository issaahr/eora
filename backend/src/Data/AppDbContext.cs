using Microsoft.EntityFrameworkCore;
using HouseholdExpenseManager.Api.Data.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using HouseholdExpenseManager.Api.Security;
using HouseholdExpenseManager.Api.Adapters.Pluggy;

namespace HouseholdExpenseManager.Api.Data;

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
    public IQueryable<Transaction> PersonalTransactions => Transactions.Where(transaction => transaction.WorkspaceId == WorkspaceId);
    public IQueryable<ManualEntryReceipt> PersonalReceipts => ManualEntryReceipts.Where(receipt => receipt.WorkspaceId == WorkspaceId);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
