using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Security;

internal static class UserProvisioningCommand
{
    internal static string NormalizeUsername(string username) => username.Trim().ToUpperInvariant();

    internal static async Task<int> RunAsync(AppDbContext database, string username)
    {
        username = username.Trim();
        string normalized = NormalizeUsername(username);
        if (normalized.Length is 0 or > 100 || username.Any(char.IsControl))
        {
            Console.Error.WriteLine("Informe um identificador de usuário válido com até 100 caracteres.");
            return 1;
        }

        Console.Error.Write("Senha (mínimo de 12 caracteres): ");
        string password = PasswordPrompt.Read();
        if (password.Length is < 12 or > 1024)
        {
            Console.Error.WriteLine("Informe uma senha entre 12 e 1024 caracteres.");
            return 1;
        }

        if (await database.Users.AnyAsync(user => user.NormalizedUsername == normalized))
        {
            Console.Error.WriteLine("O identificador já está em uso.");
            return 1;
        }

        EoraUser user = new()
        {
            Username = username,
            NormalizedUsername = normalized,
            PasswordHash = new PasswordHasher<string>().HashPassword(normalized, password)
        };
        database.Users.Add(user);
        try
        {
            await database.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (exception.InnerException is Npgsql.PostgresException
            { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            Console.Error.WriteLine("O identificador já está em uso.");
            return 1;
        }

        Console.WriteLine($"Espaço pessoal criado: {user.Workspace.Id:D}");
        return 0;
    }
}
