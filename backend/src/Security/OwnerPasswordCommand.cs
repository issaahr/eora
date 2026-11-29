using System.Text;

namespace HouseholdExpenseManager.Api.Security;

internal static class OwnerPasswordCommand
{
    public static void PrintHash()
    {
        Console.Error.Write("Senha do titular (mínimo de 12 caracteres): ");
        string password = Console.IsInputRedirected ? Console.ReadLine() ?? "" : ReadWithoutEcho();
        if (password.Length is < 12 or > 1024)
        {
            Console.Error.WriteLine("Informe uma senha entre 12 e 1024 caracteres.");
            Environment.ExitCode = 1;
            return;
        }

        Console.WriteLine(OwnerCredentials.HashPassword(password));
    }

    private static string ReadWithoutEcho()
    {
        StringBuilder input = new();
        for (ConsoleKeyInfo key = Console.ReadKey(intercept: true); key.Key != ConsoleKey.Enter; key = Console.ReadKey(intercept: true))
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                if (input.Length > 0) input.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                input.Append(key.KeyChar);
            }
        }

        Console.Error.WriteLine();
        return input.ToString();
    }
}
