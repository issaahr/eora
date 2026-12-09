using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace Eora.BackendTestRunner;

internal sealed class BackendTestReport
{
    private const string ReconciliationClass = "Eora.Api.Tests.ImportReconciliationTests.";
    private static readonly (string Method, string Label)[] BankScenarios =
    [
        ("ConnectsTwoSandboxBanksAndRenewsOnlyTheRequestedItem", "Vínculo Sandbox, concorrência e renovação"),
        ("PersonalOwnerLinksTwoBanksBehindOneProxyAndRenewsBySource", "Meu Pluggy fictício, troca de IDs e avanço da janela"),
        ("PluggyCardSandboxProfilesKeepAdjustmentsOutOfExpensesAndConfirmOnlyTheirOwnBills", "Releitura parcial de 18 de 19 e preservação do mês")
    ];
    private readonly XElement[] results;
    private readonly XElement counters;

    private BackendTestReport(XDocument report)
    {
        var schema = report.Root?.Name.Namespace ?? throw new InvalidOperationException("Relatório TRX vazio.");
        results = report.Descendants(schema + "UnitTestResult").ToArray();
        counters = report.Descendants(schema + "Counters").Single();
    }

    public static BackendTestReport Read(string file) => new(XDocument.Load(file));

    public void WriteSummary(TextWriter output)
    {
        output.WriteLine($"Backend: {results.Length} resultados, {Count("Passed")} aprovados, {Count("NotExecuted")} ignorados.");
        var reconciliation = results.Where(IsReconciliation).ToArray();
        output.WriteLine($"Reconciliação PostgreSQL: {reconciliation.Count(row => (string?)row.Attribute("outcome") == "Passed")} aprovados, " +
            $"{reconciliation.Count(row => (string?)row.Attribute("outcome") == "NotExecuted")} ignorados.");
    }

    public void RequireCompleteRun()
    {
        // O total pode crescer; valide o relatório inteiro em vez de fixar a quantidade atual de testes.
        if (results.Length == 0 || Counter("total") != results.Length || Counter("executed") != results.Length ||
            Counter("passed") != results.Length || Count("Passed") != results.Length)
            throw new InvalidOperationException("A suíte precisa executar todos os testes, sem falhas nem testes ignorados.");
        if (!results.Any(IsReconciliation))
            throw new InvalidOperationException("O grupo de reconciliação PostgreSQL não foi executado.");
        foreach (var (method, _) in BankScenarios)
        {
            string expectedName = ReconciliationClass + method;
            if (results.Count(row => Name(row) == expectedName) != 1)
                throw new InvalidOperationException($"Esperado exatamente um resultado para {expectedName}.");
        }
    }

    public async Task WriteGitHubSummaryAsync(string? file, CancellationToken cancellation)
    {
        if (string.IsNullOrWhiteSpace(file)) return;
        var summary = new StringBuilder("## Cenários bancários em PostgreSQL\n\n");
        summary.AppendLine($"- Backend: {results.Length} aprovados, zero ignorados.");
        summary.AppendLine($"- Reconciliação PostgreSQL: {results.Count(IsReconciliation)} aprovados.");
        foreach (var (_, label) in BankScenarios) summary.AppendLine($"- {label} — aprovado");
        await File.AppendAllTextAsync(file, summary.ToString(), cancellation);
    }

    private int Count(string outcome) => results.Count(row => (string?)row.Attribute("outcome") == outcome);
    private int Counter(string name) => int.Parse(counters.Attribute(name)?.Value ?? "-1", CultureInfo.InvariantCulture);
    private static string Name(XElement row) => (string?)row.Attribute("testName") ?? "";
    private static bool IsReconciliation(XElement row) => Name(row).StartsWith(ReconciliationClass, StringComparison.Ordinal);
}
