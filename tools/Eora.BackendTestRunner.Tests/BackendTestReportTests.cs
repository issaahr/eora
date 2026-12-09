using System.Xml.Linq;
using Eora.BackendTestRunner;
using Xunit;

namespace Eora.BackendTestRunner.Tests;

public sealed class BackendTestReportTests
{
    [Theory]
    [InlineData("NotExecuted")]
    [InlineData("Failed")]
    [InlineData("Timeout")]
    [InlineData("Unexpected")]
    public void NonPassingOutcomeCannotApproveSuite(string outcome)
    {
        WithReport(outcome, report => Assert.Throws<InvalidOperationException>(report.RequireCompleteRun));
    }

    [Fact]
    public void FullReportApprovesWithoutHardcodingTheSuiteSize() => WithReport("Passed", report => report.RequireCompleteRun());

    [Fact]
    public async Task GitHubSummaryPreservesTheBankingScenarios()
    {
        var reportFile = Path.GetTempFileName();
        var summaryFile = Path.GetTempFileName();
        try
        {
            ReportFixture.Write(reportFile, "Passed");
            var report = BackendTestReport.Read(reportFile);
            report.RequireCompleteRun();
            await report.WriteGitHubSummaryAsync(summaryFile, default);
            var summary = await File.ReadAllTextAsync(summaryFile);
            Assert.Contains("zero ignorados", summary);
            Assert.Contains("Vínculo Sandbox, concorrência e renovação — aprovado", summary);
            Assert.Contains("Meu Pluggy fictício, troca de IDs e avanço da janela — aprovado", summary);
            Assert.Contains("Releitura parcial de 18 de 19 e preservação do mês — aprovado", summary);
        }
        finally { File.Delete(reportFile); File.Delete(summaryFile); }
    }

    [Theory]
    [InlineData("missing-reconciliation")]
    [InlineData("missing-bank")]
    [InlineData("wrong-bank-class")]
    [InlineData("duplicate-bank")]
    [InlineData("wrong-counter")]
    [InlineData("empty")]
    public void MissingCoverageOrInconsistentCountsCannotApproveSuite(string mode)
    {
        var file = Path.GetTempFileName();
        try
        {
            ReportFixture.Write(file, "Passed", mode);
            Assert.Throws<InvalidOperationException>(() => BackendTestReport.Read(file).RequireCompleteRun());
        }
        finally { File.Delete(file); }
    }

    private static void WithReport(string outcome, Action<BackendTestReport> check)
    {
        var file = Path.GetTempFileName();
        try { ReportFixture.Write(file, outcome); check(BackendTestReport.Read(file)); }
        finally { File.Delete(file); }
    }
}

internal static class ReportFixture
{
    public static void Write(string file, string outcome, string? mode = null)
    {
        string[] methods = ["Example", "ConnectsTwoSandboxBanksAndRenewsOnlyTheRequestedItem",
            "PersonalOwnerLinksTwoBanksBehindOneProxyAndRenewsBySource",
            "PluggyCardSandboxProfilesKeepAdjustmentsOutOfExpensesAndConfirmOnlyTheirOwnBills"];
        XNamespace schema = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
        var rows = methods.Select((method, index) => new XElement(schema + "UnitTestResult",
            new XAttribute("testName", "Eora.Api.Tests.ImportReconciliationTests." + method),
            new XAttribute("outcome", index == 0 ? outcome : "Passed"))).ToList();
        if (mode == "missing-reconciliation") foreach (var row in rows) row.SetAttributeValue("testName", "Other." + Guid.NewGuid().ToString("N"));
        if (mode == "missing-bank") rows.RemoveAt(1);
        if (mode == "wrong-bank-class") rows[1].SetAttributeValue("testName", "Other." + methods[1]);
        if (mode == "duplicate-bank") rows.Add(new XElement(rows[1]));
        if (mode == "empty") rows.Clear();
        int passed = rows.Count(row => (string?)row.Attribute("outcome") == "Passed");
        var counters = new XElement(schema + "Counters", new XAttribute("total", mode == "wrong-counter" ? 99 : rows.Count),
            new XAttribute("executed", rows.Count - (outcome == "NotExecuted" ? 1 : 0)), new XAttribute("passed", passed));
        new XDocument(new XElement(schema + "TestRun", new XElement(schema + "Results", rows),
            new XElement(schema + "ResultSummary", counters))).Save(file);
    }
}
