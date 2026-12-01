using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Rules;

namespace HouseholdExpenseManager.Api.Validators.Ingestion;

public sealed class SpreadsheetMappingValidator : AbstractValidator<SpreadsheetMapping>
{
    public SpreadsheetMappingValidator()
    {
        RuleFor(mapping => mapping.Mode).IsInEnum();
        RuleFor(mapping => mapping.Accounts).Cascade(CascadeMode.Stop).NotNull()
            .Must(accounts => accounts.Count <= ImportBatchRules.MaxMovements && accounts.All(account => account is not null))
            .Must((mapping, accounts) => mapping.Mode == SpreadsheetMappingMode.SingleAccount
                ? accounts is [{ Label: null }]
                : accounts.All(account => account.Label is { Length: > 0 } label && label == label.Trim()) &&
                  accounts.Select(account => account.Label).Distinct(StringComparer.Ordinal).Count() == accounts.Count)
            .Must(accounts => accounts.GroupBy(account => account.AccountId)
                .All(group => group.Select(account => account.Kind).Distinct().Count() == 1));
        RuleForEach(mapping => mapping.Accounts).ChildRules(account =>
        {
            account.RuleFor(item => item.AccountId).GreaterThan(0);
            account.RuleFor(item => item.Kind).Must(kind => kind is IngestionAccountKind.BankAccount or IngestionAccountKind.CreditCard);
        }).When(mapping => mapping.Accounts is not null && mapping.Accounts.All(account => account is not null));
    }
}
