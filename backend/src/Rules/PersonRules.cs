namespace HouseholdExpenseManager.Api.Rules;

/// <summary>
/// Contém regras de negócio relacionadas a pessoas.
/// </summary>
public static class PersonRules
{
    /// <summary>
    /// Calcula a idade de uma pessoa com base na data de nascimento.
    /// Considera se o aniversário já ocorreu no ano atual.
    /// </summary>
    /// <param name="birthDate">Data de nascimento da pessoa.</param>
    /// <returns>A idade atual em anos completos.</returns>
    public static int CalculateAge(DateOnly birthDate)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        int age = today.Year - birthDate.Year;

        if (birthDate > today.AddYears(-age))
        {
            age--;
        }

        return age;
    }
}
