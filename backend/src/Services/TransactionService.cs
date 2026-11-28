using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;
using HouseholdExpenseManager.Api.DTOs.Transaction.Response;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Rules;
using HouseholdExpenseManager.Api.Services.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Services;

/// <summary>
/// Responsável pelos casos de uso relacionados às transações.
/// </summary>
public sealed class TransactionService(AppDbContext context)
    : ITransactionService
{
    /// <inheritdoc />
    public async Task<AccountTransactionResponse> CreateManualExpenseAsync(
        ManualExpenseRequest request,
        CancellationToken cancellationToken)
    {
        Account account = await GetAccountAsync(request.AccountId, cancellationToken);

        Transaction transaction = new()
        {
            Account = account,
            TransactionDate = request.TransactionDate,
            Description = request.Description.Trim(),
            Amount = request.Amount,
            Type = TransactionType.Expense,
            Origin = TransactionOrigin.Manual
        };

        context.Transactions.Add(transaction);
        await context.SaveChangesAsync(cancellationToken);

        return MapAccountTransaction(transaction);
    }

    /// <inheritdoc />
    public async Task<AccountTransactionResponse> UpdateManualExpenseAsync(
        int id,
        ManualExpenseRequest request,
        CancellationToken cancellationToken)
    {
        Transaction transaction = await GetManualExpenseAsync(id, cancellationToken);
        transaction.Account = await GetAccountAsync(request.AccountId, cancellationToken);
        transaction.Description = request.Description.Trim();
        transaction.Amount = request.Amount;
        transaction.TransactionDate = request.TransactionDate;

        await SaveManualExpenseChangeAsync(cancellationToken);

        return MapAccountTransaction(transaction);
    }

    /// <inheritdoc />
    public async Task DeleteManualExpenseAsync(int id, CancellationToken cancellationToken)
    {
        Transaction transaction = await GetManualExpenseAsync(id, cancellationToken);
        context.Transactions.Remove(transaction);
        await SaveManualExpenseChangeAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountTransactionResponse>> GetHistoryAsync(
        DateOnly month,
        CancellationToken cancellationToken)
    {
        DateOnly start = new(month.Year, month.Month, 1);
        DateOnly end = new(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));

        return await context.Transactions
            .AsNoTracking()
            .Where(transaction => transaction.TransactionDate >= start && transaction.TransactionDate <= end)
            .OrderByDescending(transaction => transaction.TransactionDate)
            .ThenByDescending(transaction => transaction.Id)
            .Select(transaction => new AccountTransactionResponse(
                transaction.Id,
                transaction.Account!.Id,
                transaction.Account.Name,
                transaction.Description,
                transaction.Amount,
                transaction.Type,
                transaction.TransactionDate!.Value,
                transaction.Origin == TransactionOrigin.Manual && transaction.Type == TransactionType.Expense
            ))
            .ToListAsync(cancellationToken);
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


        if (
            PersonRules.IsMinor(person.BirthDate)
            && request.Type == TransactionType.Income
        )
        {
            throw new BusinessException(
                "Menores de idade podem cadastrar apenas despesas."
            );
        }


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


    /// <summary>
    /// Lista todas as transações cadastradas.
    /// </summary>
    /// <returns>Lista de transações cadastradas.</returns>
    public async Task<IReadOnlyList<TransactionResponse>> GetAllAsync()
    {
        List<Transaction> transactions = await context.Transactions
            .AsNoTracking()
            .Where(transaction => transaction.PersonId != null)
            .Include(transaction => transaction.Person)
            .OrderByDescending(transaction => transaction.CreatedAt)
            .ToListAsync();


        return transactions
            .Select(MapToResponse)
            .ToList();
    }


    /// <summary>
    /// Lista todas as transações vinculadas a uma pessoa específica.
    /// </summary>
    /// <param name="personId">Identificador da pessoa.</param>
    /// <returns>Lista de transações da pessoa.</returns>
    public async Task<IReadOnlyList<TransactionResponse>> GetByPersonAsync(
        int personId)
    {
        bool exists = await context.People
            .AnyAsync(person => person.Id == personId);


        if (!exists)
        {
            throw new NotFoundException(
                "Pessoa não encontrada."
            );
        }


        List<Transaction> transactions = await context.Transactions
            .AsNoTracking()
            .Include(transaction => transaction.Person)
            .Where(transaction => transaction.PersonId == personId)
            .OrderByDescending(transaction => transaction.CreatedAt)
            .ToListAsync();


        return transactions
            .Select(MapToResponse)
            .ToList();
    }


    private async Task<Account> GetAccountAsync(int id, CancellationToken cancellationToken)
    {
        return await context.Accounts.FirstOrDefaultAsync(account => account.Id == id, cancellationToken)
            ?? throw new NotFoundException("Conta não encontrada.");
    }

    private async Task<Transaction> GetManualExpenseAsync(int id, CancellationToken cancellationToken)
    {
        return await context.Transactions.FirstOrDefaultAsync(transaction =>
            transaction.Id == id
            && transaction.Origin == TransactionOrigin.Manual
            && transaction.Type == TransactionType.Expense, cancellationToken)
            ?? throw new NotFoundException("Despesa manual não encontrada.");
    }

    private async Task SaveManualExpenseChangeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new NotFoundException("Despesa manual não encontrada.");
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
            true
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
