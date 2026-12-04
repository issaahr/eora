using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Eora.Api.Data;
using Eora.Api.Data.Configurations;
using Eora.Api.DTOs.Transaction.Request;
using Eora.Api.DTOs.Transaction.Response;
using Eora.Api.Enums;
using Eora.Api.Entities;
using Eora.Api.Exceptions;
using Eora.Api.Rules;
using Eora.Api.Services.Interfaces;

using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Eora.Api.Services;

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
        try
        {
            await DeleteManualTransactionAsync(id, TransactionType.Transfer, cancellationToken, version);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: SavingsContributionConfiguration.TransferForeignKeyName
                or SavingsContributionConfiguration.OwnTransferForeignKeyName or SavingsContributionConfiguration.VisibleTransferForeignKey })
        {
            throw new ConflictException("Desvincule o aporte antes de excluir a transferência.");
        }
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
        // Preserve a chave de replay das solicitações anteriores ao campo de vencimento.
        if (request.BillingDueDate is DateOnly dueDate)
        {
            payload = [.. payload, .. JsonSerializer.SerializeToUtf8Bytes(dueDate)];
        }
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

        return await LedgerQueries.ProjectHistory(context, context.PersonalTransactions.AsNoTracking()
                .Where(transaction => transaction.Id == receipt.TransactionId))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ConflictException("O lançamento desta solicitação já foi excluído.");
    }

    private async Task<AccountTransactionResponse> UpdateManualTransactionAsync(
        int id, ManualTransactionRequest request, TransactionType type, Account? destination, CancellationToken cancellationToken, uint? version)
    {
        await using var write = context.Database.IsRelational()
            ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
        Transaction transaction = await GetManualTransactionAsync(id, type, cancellationToken);
        EnsureVersion(transaction, version);
        if (await HasImportLinkAsync(id, cancellationToken))
            throw new ConflictException("Use a edição de lançamento importado para preservar a conciliação.");
        await SetManualTransactionDetailsAsync(transaction, request, destination, cancellationToken);
        await SaveExistingTransactionAsync(cancellationToken);
        var response = await LedgerQueries.ProjectHistory(context, context.PersonalTransactions.Where(entry => entry.Id == id))
            .SingleAsync(cancellationToken);
        if (write is not null) await write.CommitAsync(cancellationToken);
        return response;
    }

    private async Task DeleteManualTransactionAsync(int id, TransactionType type, CancellationToken cancellationToken, uint? version)
    {
        await using var write = context.Database.IsRelational()
            ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
        Transaction transaction = await GetManualTransactionAsync(id, type, cancellationToken);
        EnsureVersion(transaction, version);
        if (await HasImportLinkAsync(id, cancellationToken))
            transaction.IsStricken = true;
        else
            context.Transactions.Remove(transaction);
        await SaveExistingTransactionAsync(cancellationToken);
        if (write is not null) await write.CommitAsync(cancellationToken);
    }

    private async Task SetManualTransactionDetailsAsync(
        Transaction transaction, ManualTransactionRequest request, Account? destination, CancellationToken cancellationToken)
    {
        transaction.Account = await GetAccountAsync(request.AccountId, cancellationToken);
        bool cardExpense = transaction.Account.Kind == IngestionAccountKind.CreditCard &&
            transaction.Type == TransactionType.Expense;
        var dueDate = request.BillingDueDate ?? (cardExpense && !request.ClearBillingDueDate ? transaction.BillingDueDate : null);
        if (dueDate is not null && (!cardExpense || dueDate < request.TransactionDate || request.ClearBillingDueDate))
        {
            throw new BusinessException("Informe um vencimento igual ou posterior à compra em uma despesa de cartão.");
        }
        if (!cardExpense || request.ClearBillingDueDate || dueDate != transaction.BillingDueDate ||
            transaction.ReviewedBillingMonth < new DateOnly(request.TransactionDate.Year, request.TransactionDate.Month,
                IngestionMovementRules.MonthStartDay))
        {
            transaction.ReviewedBillingMonth = null;
        }
        transaction.BillingDueDate = dueDate;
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

    private Task<bool> HasImportLinkAsync(int id, CancellationToken cancellationToken) =>
        context.IngestionMovementReferences.AnyAsync(r => r.WorkspaceId == context.WorkspaceId &&
            r.TransactionId == id, cancellationToken);

    private async Task<Transaction> GetManualTransactionAsync(int id, TransactionType type, CancellationToken cancellationToken)
    {
        if (context.Database.IsRelational()) await context.LockWorkspaceAsync(cancellationToken);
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
            transaction.Version,
            transaction.BillingDueDate,
            transaction.Type == TransactionType.Expense && transaction.ReviewedBillingMonth is null &&
                transaction.BillingDueDate is null && transaction.Account.Kind == IngestionAccountKind.CreditCard,
            transaction.BillingForecastMonth, transaction.ReviewedBillingMonth,
            transaction.Type == TransactionType.Expense && transaction.Account.Kind == IngestionAccountKind.CreditCard,
            transaction.BillingForecastEvidence
        );
    }
}
