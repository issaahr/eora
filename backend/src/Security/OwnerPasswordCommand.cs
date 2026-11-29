namespace HouseholdExpenseManager.Api.Security;

internal static class OwnerPasswordCommand
{
    public static void PrintHash()
    {
        Console.Error.Write("Senha do titular (mínimo de 12 caracteres): ");
        string password = PasswordPrompt.Read();
        if (password.Length is < 12 or > 1024)
        {
            Console.Error.WriteLine("Informe uma senha entre 12 e 1024 caracteres.");
            Environment.ExitCode = 1;
            return;
        }

        Console.WriteLine(OwnerCredentials.HashPassword(password));
    }

}
