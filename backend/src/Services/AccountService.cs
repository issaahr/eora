using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Account.Request;
using HouseholdExpenseManager.Api.DTOs.Account.Response;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Services;

/// <inheritdoc />
public sealed class AccountService(AppDbContext context) : IAccountService
{
    /// <inheritdoc />
    public async Task<AccountResponse> CreateAsync(
        CreateAccountRequest request,
        CancellationToken cancellationToken)
    {
        Account account = new() { WorkspaceId = context.WorkspaceId, Name = request.Name.Trim(), Kind = request.Kind };
        context.Accounts.Add(account);
        await context.SaveChangesAsync(cancellationToken);

        return new AccountResponse(account.Id, account.Name, account.Kind);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await context.PersonalAccounts
            .AsNoTracking()
            .OrderBy(account => account.Name)
            .ThenBy(account => account.Id)
            .Select(account => new AccountResponse(account.Id, account.Name, account.Kind))
            .ToListAsync(cancellationToken);
    }
}
