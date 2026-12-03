namespace HouseholdExpenseManager.Api.Rules;

internal sealed record CardStatementCycle(DateOnly? ClosingDate, DateOnly DueDate)
{
    internal const int EstimationRuleVersion = 1;
    private const int DaysFromClosingForMovementDate = 3;

    /// <summary>Estima o mês de vencimento quando a data aponta para um único ciclo documentado.</summary>
    /// <param name="statements">Faturas coletadas para o mesmo cartão.</param>
    /// <param name="statementPostingDate">Data em que a instituição lançou a cobrança na fatura.</param>
    /// <param name="movementDate">Data genérica do movimento, quando aplicável à correlação.</param>
    /// <returns>Primeiro dia do mês estimado ou nulo quando a evidência não resolve o ciclo.</returns>
    internal static DateOnly? EstimateMonth(IEnumerable<CardStatementCycle> statements, DateOnly? statementPostingDate,
        DateOnly? movementDate)
    {
        if ((statementPostingDate ?? movementDate) is not DateOnly date) return null;

        int margin = statementPostingDate.HasValue ? 1 : DaysFromClosingForMovementDate;
        var byMonth = statements.GroupBy(statement => MonthNumber(statement.DueDate)).OrderBy(group => group.Key).ToArray();
        var candidates = byMonth.Zip(byMonth.Skip(1))
            .Where(pair => pair.Second.Key == pair.First.Key + 1)
            .Where(pair => pair.First.Count() == 1 && pair.Second.Count() == 1)
            .Select(pair => (Previous: pair.First.Single(), Current: pair.Second.Single()))
            .Where(pair => pair.Previous.ClosingDate is DateOnly previous &&
                pair.Current.ClosingDate is DateOnly current &&
                previous <= pair.Previous.DueDate && current <= pair.Current.DueDate &&
                date.DayNumber - previous.DayNumber >= margin && current.DayNumber - date.DayNumber >= margin)
            .Select(pair => StartOfMonth(pair.Current.DueDate))
            .Take(2)
            .ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }

    internal static DateOnly StartOfMonth(DateOnly date) => new(date.Year, date.Month, IngestionMovementRules.MonthStartDay);

    private static int MonthNumber(DateOnly date) => date.Year * 12 + date.Month;
}
