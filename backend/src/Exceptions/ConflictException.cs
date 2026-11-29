namespace HouseholdExpenseManager.Api.Exceptions;

/// <summary>
/// Indica que uma operação entra em conflito com o estado atual de um recurso.
/// </summary>
public sealed class ConflictException(string message) : Exception(message)
{
}
