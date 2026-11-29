using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Data.Configurations;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;
using HouseholdExpenseManager.Api.DTOs.Transaction.Response;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services.Interfaces;

using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HouseholdExpenseManager.Api.Services;

/// <summary>
/// Responsável pelos casos de uso relacionados às transações.
/// </summary>
public sealed class TransactionService(AppDbContext context)
    : ITransactionService
{
    /// <inheritdoc />
    public async Task<AccountTransactionResponse> CreateManualExpenseAsync(
        ManualTransactionRequest request,
        CancellationToken cancellationToken, Guid? idempotencyKey = null)
    {
        return await CreateManualTransactionAsync(request, TransactionType.Expense, idempotencyKey, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AccountTransactionResponse> UpdateManualExpenseAsync(
        int id,
        ManualTransactionRequest request,
        CancellationToken cancellationToken, uint? version = null)
    {
        return await UpdateManualTransactionAsync(id, request, TransactionType.Expense, null, cancellationToken, version);
    }

    /// <inheritdoc />
    public async Task DeleteManualExpenseAsync(int id, CancellationToken cancellationToken, uint? version = null)
    {
        await DeleteManualTransactionAsync(id, TransactionType.Expense, cancellationToken, version);
    }

    /// <inheritdoc />
    public async Task<AccountTransactionResponse> CreateManualIncomeAsync(
        ManualTransactionRequest request,
        CancellationToken cancellationToken, Guid? idempotencyKey = null)
    {
        return await CreateManualTransactionAsync(request, TransactionType.Income, idempotencyKey, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AccountTransactionResponse> UpdateManualIncomeAsync(
        int id,
        ManualTransactionRequest request,
        CancellationToken cancellationToken, uint? version = null)
    {
        return await UpdateManualTransactionAsync(id, request, TransactionType.Income, null, cancellationToken, version);
    }

    /// <inheritdoc />
    public async Task DeleteManualIncomeAsync(int id, CancellationToken cancellationToken, uint? version = null)
    {
        await DeleteManualTransactionAsync(id, TransactionType.Income, cancellationToken, version);
    }

    /// <inheritdoc />
    public async Task<AccountTransactionResponse> CreateManualTransferAsync(
        ManualTransferRequest request, CancellationToken cancellationToken, Guid? idempotencyKey = null)
    {
        return await CreateManualTransactionAsync(request, TransactionType.Transfer, idempotencyKey, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AccountTransactionResponse> UpdateManualTransferAsync(
        int id, ManualTransferRequest request, CancellationToken cancellationToken, uint? version = null)
    {
        Account destination = await GetTransferDestinationAsync(request, cancellationToken);
        return await UpdateManualTransactionAsync(id, request, TransactionType.Transfer, destination, cancellationToken, version);
    }

    /// <inheritdoc />
    public async Task DeleteManualTransferAsync(int id, CancellationToken cancellationToken, uint? version = null)
    {
        await DeleteManualTransactionAsync(id, TransactionType.Transfer, cancellationToken, version);
    }

    /// <inheritdoc />
    public async Task<TransactionCategoryResponse> SetCategoryAsync(
        int id,
        SetTransactionCategoryRequest request,
        CancellationToken cancellationToken,
        uint? version = null)
    {
        const string transactionNotFound = "Lançamento do Livro-caixa não encontrado.";
        Transaction transaction = await context.PersonalTransactions.FirstOrDefaultAsync(
            entry => entry.Id == id && entry.AccountId != null, cancellationToken)
            ?? throw new NotFoundException(transactionNotFound);
        EnsureVersion(transaction, version);

        Category? category = null;
        if (request.CategoryId is int categoryId)
        {
            category = await context.PersonalCategories.FirstOrDefaultAsync(
                entry => entry.Id == categoryId, cancellationToken)
                ?? throw new NotFoundException("Categoria não encontrada.");
        }

        transaction.CategoryId = category?.Id;
        transaction.Category = category;
        transaction.CategoryManuallySet = true;
        await SaveExistingTransactionAsync(cancellationToken);

        return new TransactionCategoryResponse(id, category?.Id, category?.Name, transaction.CategoryManuallySet, transaction.Version);
    }

    /// <inheritdoc />
    public async Task<MonthlyInsightsResponse> GetMonthlyInsightsAsync(DateOnly month, CancellationToken cancellationToken)
    {
        DateOnly previousMonth = month == DateOnly.MinValue ? month : month.AddMonths(-1);
        List<MonthlyLedgerTotal> monthlyTotals = await QueryMonthlyLedgerTotalsAsync(previousMonth, month, cancellationToken);
        ILookup<bool, MonthlyLedgerTotal> totalsByPeriod = monthlyTotals
            .ToLookup(total => total.Year == month.Year && total.Month == month.Month);
        IEnumerable<MonthlyLedgerTotal> totals = totalsByPeriod[true];
        decimal income = totals.Where(total => total.Type == TransactionType.Income).Sum(total => total.Amount);
        List<MonthlyLedgerTotal> expenses = totals.Where(total => total.Type == TransactionType.Expense).ToList();
        decimal expense = expenses.Sum(total => total.Amount);
        decimal uncategorizedExpense = expenses.Where(total => total.CategoryId == null).Sum(total => total.Amount);

        return new MonthlyInsightsResponse(
            month,
            FormatDecimal(income),
            FormatDecimal(expense),
            FormatDecimal(income - expense),
            FormatDecimal(uncategorizedExpense),
            expenses.Where(total => total.CategoryId.HasValue)
                .OrderBy(total => total.CategoryId)
                .Select(total => new MonthlyCategorySpendingResponse(
                    total.CategoryId!.Value,
                    total.CategoryName!,
                    FormatDecimal(total.Amount)))
                .ToList(),
            BuildSpendingComparison(previousMonth, totals, totalsByPeriod[false]));
    }

    private static MonthlySpendingComparisonResponse? BuildSpendingComparison(
        DateOnly previousMonth,
        IEnumerable<MonthlyLedgerTotal> currentTotals,
        IEnumerable<MonthlyLedgerTotal> previousTotals)
    {
        if (!currentTotals.Any() || !previousTotals.Any())
        {
            return null;
        }

        var categoryChanges = currentTotals.Select(total => (Total: total, IsCurrentMonth: true))
            .Concat(previousTotals.Select(total => (Total: total, IsCurrentMonth: false)))
            .Where(entry => entry.Total.CategoryId.HasValue)
            .GroupBy(entry => entry.Total.CategoryId!.Value)
            .OrderBy(group => group.Key)
            .Select(group =>
            {
                decimal current = group.Where(entry => entry.IsCurrentMonth).Sum(entry => entry.Total.Amount);
                decimal previous = group.Where(entry => !entry.IsCurrentMonth).Sum(entry => entry.Total.Amount);
                decimal change = current - previous;
                return (Change: change, Response: new MonthlyCategoryChangeResponse(
                    group.Key,
                    group.First().Total.CategoryName!,
                    FormatDecimal(current),
                    FormatDecimal(previous),
                    FormatDecimal(change)));
            })
            .ToList();

        return new MonthlySpendingComparisonResponse(
            previousMonth,
            categoryChanges.Select(category => category.Response).ToList(),
            categoryChanges.Where(category => category.Change > 0m)
                .OrderByDescending(category => category.Change)
                .ThenBy(category => category.Response.CategoryId)
                .Take(3)
                .Select(category => category.Response)
                .ToList());
    }

    private Task<List<MonthlyLedgerTotal>> QueryMonthlyLedgerTotalsAsync(
        DateOnly firstMonth,
        DateOnly lastMonth,
        CancellationToken cancellationToken)
    {
        return QueryHistoryPeriod(firstMonth, EndOfMonth(lastMonth))
            .Where(transaction => transaction.Type == TransactionType.Income || transaction.Type == TransactionType.Expense)
            .GroupBy(transaction => new
            {
                transaction.TransactionDate!.Value.Year,
                transaction.TransactionDate.Value.Month,
                transaction.Type,
                CategoryId = transaction.Type == TransactionType.Expense ? transaction.CategoryId : null,
                CategoryName = transaction.Type == TransactionType.Expense && transaction.Category != null
                    ? transaction.Category.Name
                    : null
            })
            .Select(group => new MonthlyLedgerTotal(
                group.Key.Year, group.Key.Month, group.Key.Type, group.Key.CategoryId, group.Key.CategoryName,
                group.Sum(transaction => transaction.Amount)))
            .ToListAsync(cancellationToken);
    }

    private sealed record MonthlyLedgerTotal(
        int Year,
        int Month,
        TransactionType Type,
        int? CategoryId,
        string? CategoryName,
        decimal Amount);

    private static string FormatDecimal(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public async Task<MonthlyHistoryResponse> GetPagedHistoryAsync(HistoryQuery query, CancellationToken cancellationToken)
    {
        await using var snapshot = context.Database.IsRelational()
            ? await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
            : null;
        IQueryable<Transaction> history = QueryHistory(query.Month, query.AccountId);
        if (query.Type is TransactionType type)
        {
            history = history.Where(transaction => transaction.Type == type);
        }

        if (query.CategoryId is int categoryId)
        {
            history = history.Where(transaction => transaction.CategoryId == categoryId);
        }
        else if (query.Uncategorized)
        {
            history = history.Where(transaction => transaction.CategoryId == null);
        }

        int? accountId = query.AccountId;
        var totals = await history.GroupBy(_ => 1)
            .Select(group => new
            {
                Count = group.Count(),
                Income = group.Sum(transaction => transaction.Type == TransactionType.Income ? transaction.Amount : 0m),
                Expense = group.Sum(transaction => transaction.Type == TransactionType.Expense ? transaction.Amount : 0m),
                Transfers = group.Sum(transaction =>
                    accountId != null && transaction.Type == TransactionType.Transfer
                        ? transaction.DestinationAccountId == accountId ? transaction.Amount : -transaction.Amount
                        : 0m)
            })
            .SingleOrDefaultAsync(cancellationToken);

        int count = totals?.Count ?? 0;
        int lastPage = count == 0 ? 1 : (count - 1) / query.PageSize + 1;
        int page = Math.Min(query.Page, lastPage);
        List<AccountTransactionResponse> items = await ProjectHistory(
            OrderHistory(history).Skip((page - 1) * query.PageSize).Take(query.PageSize))
            .ToListAsync(cancellationToken);
        if (snapshot is not null)
        {
            await snapshot.CommitAsync(cancellationToken);
        }

        decimal income = totals?.Income ?? 0m;
        decimal expense = totals?.Expense ?? 0m;
        decimal netMovement = income - expense + (totals?.Transfers ?? 0m);
        return new MonthlyHistoryResponse(items, page, query.PageSize, count,
            income.ToString("0.00", CultureInfo.InvariantCulture),
            expense.ToString("0.00", CultureInfo.InvariantCulture),
            netMovement.ToString("0.00", CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountTransactionResponse>> GetHistoryAsync(
        DateOnly month, CancellationToken cancellationToken, TransactionPageQuery? query = null)
    {
        query ??= new();
        return await ProjectHistory(OrderHistory(QueryHistory(month, null))
            .Skip(query.GetOffset())
            .Take(query.PageSize))
            .ToListAsync(cancellationToken);
    }

    private IQueryable<Transaction> QueryHistory(DateOnly month, int? accountId)
    {
        DateOnly start = new(month.Year, month.Month, 1);
        IQueryable<Transaction> history = QueryHistoryPeriod(start, EndOfMonth(month));
        return accountId.HasValue
            ? history.Where(transaction => transaction.AccountId == accountId || transaction.DestinationAccountId == accountId)
            : history;
    }

    private IQueryable<Transaction> QueryHistoryPeriod(DateOnly start, DateOnly end)
    {
        return context.PersonalTransactions.AsNoTracking()
            .Where(transaction => transaction.TransactionDate >= start && transaction.TransactionDate <= end);
    }

    private static DateOnly EndOfMonth(DateOnly month) =>
        new(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));

    private static IOrderedQueryable<Transaction> OrderHistory(IQueryable<Transaction> history)
    {
        return history.OrderByDescending(transaction => transaction.TransactionDate)
            .ThenByDescending(transaction => transaction.Id);
    }

    private static IQueryable<AccountTransactionResponse> ProjectHistory(IQueryable<Transaction> history)
    {
        return history.Select(transaction => new AccountTransactionResponse(
                transaction.Id,
                transaction.Account!.Id,
                transaction.Account.Name,
                transaction.Description,
                transaction.Amount,
                transaction.Type,
                transaction.TransactionDate!.Value,
                transaction.Origin == TransactionOrigin.Manual && transaction.Type == TransactionType.Expense,
                transaction.DestinationAccountId,
                transaction.DestinationAccount != null ? transaction.DestinationAccount.Name : null,
                transaction.Origin == TransactionOrigin.Manual && transaction.Type == TransactionType.Transfer,
                transaction.Origin == TransactionOrigin.Manual && transaction.Type == TransactionType.Income,
                transaction.CategoryId,
                transaction.Category != null ? transaction.Category.Name : null,
                transaction.CategoryManuallySet,
                transaction.Version
            ));
    }

    /// <summary>
    /// Cria uma nova transação associada a uma pessoa.
    /// </summary>
    /// <param name="request">Dados da transação.</param>
    /// <returns>A transação criada.</returns>
    public async Task<TransactionResponse> CreateAsync(
        CreateTransactionRequest request)
    {
        Person person = await context.People
            .FirstOrDefaultAsync(p => p.Id == request.PersonId)
            ?? throw new NotFoundException(
                "Pessoa não encontrada."
            );

        Transaction transaction = new()
        {
            Description = request.Description.Trim(),
            Amount = request.Amount,
            Type = request.Type,
            PersonId = person.Id,
            Person = person
        };


        context.Transactions.Add(transaction);

        await context.SaveChangesAsync();


        return MapToResponse(transaction);
    }


    /// <inheritdoc />
    public Task<IReadOnlyList<TransactionResponse>> GetAllAsync(
        TransactionPageQuery? query = null, CancellationToken cancellationToken = default)
    {
        return ListLegacyAsync(context.Transactions.Where(transaction => transaction.PersonId != null),
            query ?? new(), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TransactionResponse>> GetByPersonAsync(
        int personId, TransactionPageQuery? query = null, CancellationToken cancellationToken = default)
    {
        bool exists = await context.People.AnyAsync(person => person.Id == personId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException("Pessoa não encontrada.");
        }

        return await ListLegacyAsync(context.Transactions.Where(transaction => transaction.PersonId == personId),
            query ?? new(), cancellationToken);
    }

    private static async Task<IReadOnlyList<TransactionResponse>> ListLegacyAsync(
        IQueryable<Transaction> transactions, TransactionPageQuery query, CancellationToken cancellationToken)
    {
        List<Transaction> page = await transactions
            .AsNoTracking()
            .Include(transaction => transaction.Person)
            .OrderByDescending(transaction => transaction.CreatedAt)
            .ThenByDescending(transaction => transaction.Id)
            .Skip(query.GetOffset())
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return page.Select(MapToResponse).ToList();
    }


    private async Task<AccountTransactionResponse> CreateManualTransactionAsync(
        ManualTransactionRequest request, TransactionType type, Guid? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey == Guid.Empty)
        {
            throw new BusinessException("Informe uma chave de idempotência válida.");
        }

        ManualEntryReceipt? receipt = null;
        if (idempotencyKey is Guid key)
        {
            string hash = HashManualRequest(request, type);
            AccountTransactionResponse? replay = await ReplayManualEntryAsync(key, hash, cancellationToken);
            if (replay is not null)
            {
                return replay;
            }

            receipt = new ManualEntryReceipt { WorkspaceId = context.WorkspaceId, Id = key, RequestHash = hash };
        }

        Account? destination = request is ManualTransferRequest transfer
            ? await GetTransferDestinationAsync(transfer, cancellationToken)
            : null;
        Transaction transaction = new()
        {
            WorkspaceId = context.WorkspaceId,
            Description = request.Description.Trim(),
            Type = type,
            Origin = TransactionOrigin.Manual
        };
        await SetManualTransactionDetailsAsync(transaction, request, destination, cancellationToken);
        context.Transactions.Add(transaction);
        if (receipt is not null)
        {
            receipt.Transaction = transaction;
            context.ManualEntryReceipts.Add(receipt);
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (receipt is not null && exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ManualEntryReceiptConfiguration.PrimaryKey
        })
        {
            context.Entry(receipt).State = EntityState.Detached;
            context.Entry(transaction).State = EntityState.Detached;
            return await ReplayManualEntryAsync(receipt.Id, receipt.RequestHash, cancellationToken)
                ?? throw new ConflictException("Não foi possível confirmar o lançamento anterior.");
        }

        return MapAccountTransaction(transaction);
    }

    private static string HashManualRequest(ManualTransactionRequest request, TransactionType type)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Type = type,
            request.AccountId,
            DestinationAccountId = (request as ManualTransferRequest)?.DestinationAccountId,
            Description = request.Description.Trim(),
            Amount = request.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            request.TransactionDate
        });
        return Convert.ToHexString(SHA256.HashData(payload));
    }

    private async Task<AccountTransactionResponse?> ReplayManualEntryAsync(
        Guid key, string hash, CancellationToken cancellationToken)
    {
        ManualEntryReceipt? receipt = await context.PersonalReceipts.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.Id == key, cancellationToken);
        if (receipt is null)
        {
            return null;
        }
        if (receipt.RequestHash != hash)
        {
            throw new ConflictException("Esta chave de idempotência já foi usada com outros dados.");
        }

        return await ProjectHistory(context.PersonalTransactions.AsNoTracking()
                .Where(transaction => transaction.Id == receipt.TransactionId))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ConflictException("O lançamento desta solicitação já foi excluído.");
    }

    private async Task<AccountTransactionResponse> UpdateManualTransactionAsync(
        int id, ManualTransactionRequest request, TransactionType type, Account? destination, CancellationToken cancellationToken, uint? version)
    {
        Transaction transaction = await GetManualTransactionAsync(id, type, cancellationToken);
        EnsureVersion(transaction, version);
        await SetManualTransactionDetailsAsync(transaction, request, destination, cancellationToken);
        await SaveExistingTransactionAsync(cancellationToken);
        return MapAccountTransaction(transaction);
    }

    private async Task DeleteManualTransactionAsync(int id, TransactionType type, CancellationToken cancellationToken, uint? version)
    {
        Transaction transaction = await GetManualTransactionAsync(id, type, cancellationToken);
        EnsureVersion(transaction, version);
        context.Transactions.Remove(transaction);
        await SaveExistingTransactionAsync(cancellationToken);
    }

    private async Task SetManualTransactionDetailsAsync(
        Transaction transaction, ManualTransactionRequest request, Account? destination, CancellationToken cancellationToken)
    {
        transaction.Account = await GetAccountAsync(request.AccountId, cancellationToken);
        transaction.DestinationAccount = destination;
        transaction.Description = request.Description.Trim();
        transaction.Amount = request.Amount;
        transaction.TransactionDate = request.TransactionDate;
    }

    private async Task<Account> GetTransferDestinationAsync(ManualTransferRequest request, CancellationToken cancellationToken)
    {
        if (request.AccountId == request.DestinationAccountId)
        {
            throw new BusinessException("As contas de origem e destino devem ser diferentes.");
        }

        return await GetAccountAsync(request.DestinationAccountId, cancellationToken);
    }

    private async Task<Account> GetAccountAsync(int id, CancellationToken cancellationToken)
    {
        return await context.PersonalAccounts.FirstOrDefaultAsync(account => account.Id == id, cancellationToken)
            ?? throw new NotFoundException("Conta não encontrada.");
    }

    private async Task<Transaction> GetManualTransactionAsync(int id, TransactionType type, CancellationToken cancellationToken)
    {
        return await context.PersonalTransactions.Include(transaction => transaction.Category).FirstOrDefaultAsync(transaction =>
            transaction.Id == id
            && transaction.Origin == TransactionOrigin.Manual
            && transaction.Type == type, cancellationToken)
            ?? throw new NotFoundException("Lançamento manual não encontrado.");
    }

    private static void EnsureVersion(Transaction transaction, uint? expectedVersion)
    {
        if (expectedVersion is uint version && transaction.Version != version)
        {
            throw new ConflictException("O lançamento foi alterado. Consulte a versão atual antes de tentar novamente.");
        }
    }

    private async Task SaveExistingTransactionAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("O lançamento foi alterado ou removido durante a operação.");
        }
    }

    private static AccountTransactionResponse MapAccountTransaction(Transaction transaction)
    {
        return new AccountTransactionResponse(
            transaction.Id,
            transaction.Account!.Id,
            transaction.Account.Name,
            transaction.Description,
            transaction.Amount,
            transaction.Type,
            transaction.TransactionDate!.Value,
            transaction.Type == TransactionType.Expense,
            transaction.DestinationAccount?.Id,
            transaction.DestinationAccount?.Name,
            transaction.Type == TransactionType.Transfer,
            transaction.Type == TransactionType.Income,
            transaction.CategoryId,
            transaction.Category?.Name,
            transaction.CategoryManuallySet,
            transaction.Version
        );
    }

    /// <summary>
    /// Converte uma entidade para o DTO de resposta.
    /// </summary>
    private static TransactionResponse MapToResponse(
        Transaction transaction)
    {
        return new TransactionResponse
        {
            Id = transaction.Id,
            Description = transaction.Description,
            Amount = transaction.Amount,
            Type = transaction.Type,
            PersonId = transaction.Person!.Id,
            PersonName = transaction.Person.Name,
            CreatedAt = transaction.CreatedAt
        };
    }
}
