using Eora.Api.Data;
using Eora.Api.DTOs.Transaction.Response;
using Eora.Api.Entities;
using Eora.Api.Enums;
using Microsoft.EntityFrameworkCore;

namespace Eora.Api.Services;

internal static class LedgerQueries
{
    /// <summary>Seleciona lançamentos pelo mês revisado, vencimento, previsão ou data da movimentação, nessa ordem.</summary>
    /// <param name="context">Contexto com o espaço pessoal da operação.</param>
    /// <param name="firstMonth">Primeiro mês incluído.</param>
    /// <param name="stricken">Seleciona exclusivamente os lançamentos riscados.</param>
    /// <param name="lastMonth">Último mês incluído.</param>
    /// <returns>Consulta ao Livro-caixa no intervalo inclusive.</returns>
    public static IQueryable<Transaction> ForMonths(AppDbContext context, DateOnly firstMonth, DateOnly lastMonth, bool stricken = false)
    {
        DateOnly start = new(firstMonth.Year, firstMonth.Month, 1);
        DateOnly end = new(lastMonth.Year, lastMonth.Month, DateTime.DaysInMonth(lastMonth.Year, lastMonth.Month));
        return context.WorkspaceTransactions.AsNoTracking().Where(t => t.IsStricken == stricken).Where(transaction =>
            (transaction.ReviewedBillingMonth ?? transaction.BillingDueDate ??
                transaction.BillingForecastMonth ?? transaction.TransactionDate) >= start &&
            (transaction.ReviewedBillingMonth ?? transaction.BillingDueDate ??
                transaction.BillingForecastMonth ?? transaction.TransactionDate) <= end);
    }

    /// <summary>Agrupa receitas e despesas por mês e detalha as despesas por categoria.</summary>
    /// <param name="history">Consulta ao histórico já filtrado para a operação.</param>
    /// <returns>Consulta aos agregados mensais em valores decimais.</returns>
    public static IQueryable<MonthlyLedgerTotal> MonthlyTotals(IQueryable<Transaction> history)
    {
        return history
            .Where(transaction => transaction.Type == TransactionType.Income || transaction.Type == TransactionType.Expense)
            .Where(transaction => transaction.Type != TransactionType.Expense || transaction.ReviewedBillingMonth != null ||
                transaction.BillingDueDate != null ||
                transaction.Account!.Kind != IngestionAccountKind.CreditCard)
            .Select(transaction => new
            {
                EffectiveDate = (transaction.ReviewedBillingMonth ?? transaction.BillingDueDate ?? transaction.TransactionDate)!.Value,
                transaction.Amount,
                transaction.Type,
                CategoryId = transaction.Type == TransactionType.Expense ? transaction.CategoryId : null,
                CategoryName = transaction.Type == TransactionType.Expense && transaction.Category != null
                    ? transaction.Category.Name
                    : null
            })
            .GroupBy(entry => new { entry.EffectiveDate.Year, entry.EffectiveDate.Month, entry.Type, entry.CategoryId, entry.CategoryName })
            .Select(group => new MonthlyLedgerTotal
            {
                Year = group.Key.Year,
                Month = group.Key.Month,
                Type = group.Key.Type,
                CategoryId = group.Key.CategoryId,
                CategoryName = group.Key.CategoryName,
                Amount = group.Sum(entry => entry.Amount)
            });
    }

    internal static IQueryable<AccountTransactionResponse> ProjectHistory(AppDbContext context, IQueryable<Transaction> history)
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
                transaction.Version,
                transaction.BillingDueDate,
                transaction.Type == TransactionType.Expense && transaction.ReviewedBillingMonth == null &&
                    transaction.BillingDueDate == null && transaction.Account.Kind == IngestionAccountKind.CreditCard,
                transaction.BillingForecastMonth,
                transaction.ReviewedBillingMonth,
                transaction.Type == TransactionType.Expense && transaction.Account.Kind == IngestionAccountKind.CreditCard,
                transaction.BillingForecastEvidence,
                context.IngestionMovementReferences.Any(r => r.WorkspaceId == context.WorkspaceId && r.TransactionId == transaction.Id),
                transaction.IsStricken,
                context.BankLinkedEntryIds.Contains(transaction.Id)
            ));
    }
}

internal sealed class MonthlyLedgerTotal
{
    public int Year { get; init; }
    public int Month { get; init; }
    public TransactionType Type { get; init; }
    public int? CategoryId { get; init; }
    public string? CategoryName { get; init; }
    public decimal Amount { get; init; }
}
