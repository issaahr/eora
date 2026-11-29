using System.Text;

namespace HouseholdExpenseManager.Api.Security;

internal static class PasswordPrompt
{
    internal static string Read()
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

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
