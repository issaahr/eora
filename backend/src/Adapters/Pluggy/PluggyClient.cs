using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.WebUtilities;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed class PluggyClient(HttpClient http, PluggyOptions options)
{
    private const int MaxPages = 500;
    private string? apiKey;

    /// <summary>Confirma o vínculo com o conector Sandbox configurado e o estado do item.</summary>
    /// <param name="itemId">Referência externa do item.</param>
    /// <param name="now">Instante usado para verificar a validade do consentimento.</param>
    /// <param name="cancellationToken">Cancelamento da consulta.</param>
    /// <returns>O conector verificado para a leitura do item.</returns>
    internal async Task<PluggyConnector> EnsureSandboxItemAsync(Guid itemId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var item = await ReadAsync<PluggyItem>($"/items/{itemId:D}", cancellationToken);
        if (item.Id != itemId || item.Connector is not { IsSandbox: true } connector ||
            connector.Id != options.SandboxConnectorId)
        {
            throw new PluggyReadException();
        }
        var state = PluggyWireValues.ParseItemState(item.Status);
        if (state == PluggyItemState.RequiresReauthorization || item.ConsentExpiresAt <= now)
        {
            throw new PluggyReadException(reauthorizationRequired: true);
        }
        if (state != PluggyItemState.Updated)
        {
            throw new PluggyReadException();
        }
        return connector;
    }

    internal IAsyncEnumerable<PluggyAccount> ReadAccountsAsync(Guid itemId, CancellationToken cancellationToken) =>
        ReadPagesAsync<PluggyAccount>($"/accounts?itemId={itemId:D}", cancellationToken);

    internal IAsyncEnumerable<PluggyBill> ReadBillsAsync(Guid accountId, CancellationToken cancellationToken) =>
        ReadPagesAsync<PluggyBill>($"/bills?accountId={accountId:D}", cancellationToken);

    /// <summary>Pagina o histórico disponível ou, em leitura incremental, os movimentos criados desde o marcador.</summary>
    /// <param name="accountId">Conta externa já vinculada ao item.</param>
    /// <param name="createdAfter">Marcador da leitura incremental. Nulo para uma leitura completa.</param>
    /// <param name="cancellationToken">Cancelamento da leitura.</param>
    /// <returns>Páginas de movimentos na ordem entregue pelo provedor.</returns>
    internal async IAsyncEnumerable<IReadOnlyList<PluggyTransaction>> ReadTransactionsAsync(
        Guid accountId, DateTimeOffset? createdAfter,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        string path = $"/v2/transactions?accountId={accountId:D}";
        if (createdAfter is { } since)
        {
            path = QueryHelpers.AddQueryString(path, "createdAtFrom",
                since.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        }
        string request = path;
        HashSet<string> seen = [];
        for (int page = 0; page < MaxPages; page++)
        {
            var result = await ReadAsync<PluggyPage<PluggyTransaction>>(request, cancellationToken);
            yield return result.Results ?? throw new PluggyReadException();
            if (result.Next is null) yield break;
            var cursor = QueryHelpers.ParseQuery(result.Next).GetValueOrDefault("after");
            if (cursor.Count != 1 || string.IsNullOrWhiteSpace(cursor[0]) || !seen.Add(cursor[0]!))
            {
                throw new PluggyReadException();
            }
            request = QueryHelpers.AddQueryString(path, "after", cursor[0]!);
        }
        throw new PluggyReadException();
    }

    private async IAsyncEnumerable<T> ReadPagesAsync<T>(string path, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (int page = 1; page <= MaxPages; page++)
        {
            var current = QueryHelpers.AddQueryString(path, "page", page.ToString(CultureInfo.InvariantCulture));
            var result = await ReadAsync<PluggyPage<T>>(current, cancellationToken);
            foreach (var entry in result.Results ?? throw new PluggyReadException())
            {
                yield return entry;
            }
            if (page >= (result.TotalPages ?? 1)) yield break;
        }
        throw new PluggyReadException();
    }

    private async Task<T> ReadAsync<T>(string path, CancellationToken cancellationToken)
    {
        apiKey ??= await AuthenticateAsync(cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-API-KEY", apiKey);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new PluggyReadException(delay: response.StatusCode == HttpStatusCode.TooManyRequests
                ? response.Headers.RetryAfter?.Delta : null);
        }
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken) ?? throw new PluggyReadException();
    }

    private async Task<string> AuthenticateAsync(CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync("/auth",
            new { options.ClientId, options.ClientSecret }, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new PluggyReadException();
        var result = await response.Content.ReadFromJsonAsync<PluggyApiKey>(cancellationToken);
        return string.IsNullOrWhiteSpace(result?.ApiKey) ? throw new PluggyReadException() : result.ApiKey;
    }
}

internal sealed class PluggyReadException(bool reauthorizationRequired = false, TimeSpan? delay = null)
    : Exception("A leitura da conexão Pluggy não foi concluída.")
{
    internal bool ReauthorizationRequired { get; } = reauthorizationRequired;
    internal TimeSpan? Delay { get; } = delay;
}

internal sealed record PluggyApiKey(string ApiKey);
internal sealed record PluggyConnector(int Id, bool IsSandbox, bool IsOpenFinance = false);
internal sealed record PluggyItem(Guid Id, PluggyConnector? Connector, string? Status, DateTimeOffset? ConsentExpiresAt);
internal sealed record PluggyPage<T>(IReadOnlyList<T>? Results, int? TotalPages, string? Next);
internal sealed record PluggyAccount(Guid Id, Guid ItemId, string? Type, string? Subtype, string? CurrencyCode);
internal sealed record PluggyBill(Guid Id, string? DueDate, string? BillClosingDate);
internal sealed record PluggyCard(Guid? BillId, string? PurchaseDate, int? InstallmentNumber, int? TotalInstallments,
    string? BillForecastDate, string? BillPostDate = null, string? PaymentType = null);
internal sealed record PluggyTransaction(Guid Id, Guid AccountId, string? Date, string? Description, decimal Amount,
    string? Type, string? CurrencyCode, string? Status, string? Category, PluggyCard? CreditCardMetadata,
    string? BillForecastDate, string? OperationType = null);
