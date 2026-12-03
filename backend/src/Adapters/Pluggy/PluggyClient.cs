using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed class PluggyClient(HttpClient http, PluggyOptions options)
{
    private const int MaxPages = 500;
    private string? apiKey;

    /// <summary>Confirma que o item usa um conector permitido e já concluiu a autorização.</summary>
    /// <param name="itemId">Referência externa do item.</param>
    /// <param name="now">Instante usado para verificar a validade do consentimento.</param>
    /// <param name="cancellationToken">Cancelamento da consulta.</param>
    /// <returns>Item verificado para a sincronização.</returns>
    internal async Task<PluggyItem> ReadAuthorizedItemAsync(Guid itemId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var item = await ReadAllowedItemAsync(itemId, cancellationToken);
        var state = PluggyWireValues.ParseItemState(item.Status);
        if (state == PluggyItemState.RequiresReauthorization || item.ConsentExpiresAt <= now)
        {
            throw new PluggyReadException(reauthorizationRequired: true);
        }
        if (state != PluggyItemState.Updated)
        {
            throw new PluggyReadException();
        }
        return item;
    }

    internal async Task<PluggyItem> ReadAllowedItemAsync(Guid itemId, CancellationToken cancellationToken)
    {
        var item = await ReadAsync<PluggyItem>($"/items/{itemId:D}", cancellationToken);
        return item.Id == itemId && item.Connector is { } connector && options.Allows(connector)
            ? item : throw new PluggyReadException();
    }

    internal async Task<string> CreateConnectTokenAsync(Guid? itemId, Guid attemptId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/connect_token");
        var redirect = options.ConfiguredRedirectUri is { } uri
            ? QueryHelpers.AddQueryString(uri, PluggyOptions.OAuthAttemptParameter, attemptId.ToString("D")) : null;
        request.Content = JsonContent.Create(new PluggyConnectTokenRequest(itemId,
            new(attemptId.ToString("D"), redirect)), options: JsonSerializerOptions.Web);
        var token = await SendAsync<PluggyConnectToken>(request, cancellationToken);
        return string.IsNullOrWhiteSpace(token.AccessToken) ? throw new PluggyReadException() : token.AccessToken;
    }

    internal IAsyncEnumerable<PluggyAccount> ReadAccountsAsync(Guid itemId, CancellationToken cancellationToken) =>
        ReadPagesAsync<PluggyAccount>($"/accounts?itemId={itemId:D}", cancellationToken);

    internal async Task<Dictionary<Guid, HouseholdExpenseManager.Api.Rules.CardStatementCycle>> ReadCyclesAsync(
        Guid accountId, CancellationToken token)
    {
        Dictionary<Guid, HouseholdExpenseManager.Api.Rules.CardStatementCycle> cycles = [];
        await foreach (var bill in ReadBillsAsync(accountId, token))
            if (bill.Id != Guid.Empty && PluggyMovementMapper.CivilDate(bill.DueDate) is DateOnly due && due != DateOnly.MinValue)
                cycles[bill.Id] = new(PluggyMovementMapper.CivilDate(bill.BillClosingDate), due);
        return cycles;
    }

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

    internal async IAsyncEnumerable<IReadOnlyList<PluggyTransaction>> ReadUnambiguousTransactionsAsync(
        Guid accountId, DateTimeOffset? createdAfter, PluggyReferenceMap map,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var aliases = map.Accounts.GetValueOrDefault(accountId)?.Movements;
        var pages = ReadTransactionsAsync(accountId, createdAfter, cancellationToken);
        if (aliases is not { Count: > 0 })
        {
            await foreach (var page in pages) yield return page;
            yield break;
        }

        // A leitura incremental pode omitir o ID antigo que ainda está no histórico do provedor.
        var targets = aliases.Values.ToHashSet();
        var seen = new Dictionary<Guid, Guid>();
        if (createdAfter.HasValue)
        {
            await foreach (var page in ReadTransactionsAsync(accountId, null, cancellationToken))
                CheckMovementAliases(page, aliases, targets, seen);
        }

        // Só libere páginas após conferir a última. A colisão pode estar em outra página.
        var verified = new List<IReadOnlyList<PluggyTransaction>>();
        await foreach (var page in pages)
        {
            CheckMovementAliases(page, aliases, targets, seen);
            verified.Add(page);
        }
        foreach (var page in verified) yield return page;
    }

    private static void CheckMovementAliases(IReadOnlyList<PluggyTransaction> page,
        Dictionary<Guid, Guid> aliases, HashSet<Guid> targets, Dictionary<Guid, Guid> seen)
    {
        foreach (var movement in page)
        {
            var canonical = aliases.GetValueOrDefault(movement.Id, movement.Id);
            if (!targets.Contains(canonical)) continue;
            if (seen.TryGetValue(canonical, out Guid previous) && previous != movement.Id)
                throw new PluggyMovementAliasConflict();
            seen[canonical] = movement.Id;
        }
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
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        return await SendAsync<T>(request, cancellationToken);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            apiKey ??= await AuthenticateAsync(cancellationToken);
            request.Headers.Add("X-API-KEY", apiKey);
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new PluggyReadException(delay: response.StatusCode == HttpStatusCode.TooManyRequests
                    ? response.Headers.RetryAfter?.Delta : null);
            }
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken) ?? throw new PluggyReadException();
        }
        catch (Exception error) when (error is HttpRequestException or IOException or JsonException ||
            error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new PluggyReadException(inner: error);
        }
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

internal sealed class PluggyReadException(bool reauthorizationRequired = false, TimeSpan? delay = null, Exception? inner = null)
    : Exception("A leitura da conexão Pluggy não foi concluída.", inner)
{
    internal bool ReauthorizationRequired { get; } = reauthorizationRequired;
    internal TimeSpan? Delay { get; } = delay;
}

internal sealed record PluggyApiKey(string ApiKey);
internal sealed record PluggyConnector(int Id, bool IsSandbox, bool IsOpenFinance = false, string? Name = null);
internal sealed record PluggyItem(Guid Id, PluggyConnector? Connector, string? Status, DateTimeOffset? ConsentExpiresAt,
    string? ClientUserId = null, DateTimeOffset? LastUpdatedAt = null);
internal sealed record PluggyConnectToken(string AccessToken);
internal sealed record PluggyConnectTokenRequest(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ItemId, PluggyConnectTokenOptions Options);
internal sealed record PluggyConnectTokenOptions(string ClientUserId,
    [property: JsonPropertyName("oauthRedirectUri"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OAuthRedirectUri,
    bool AvoidDuplicates = true);
internal sealed record PluggyPage<T>(IReadOnlyList<T>? Results, int? TotalPages, string? Next);
internal sealed record PluggyAccount(Guid Id, Guid ItemId, string? Type, string? Subtype, string? CurrencyCode,
    PluggyBankData? BankData = null);
internal sealed record PluggyBankData(string? TransferNumber);
internal sealed record PluggyBill(Guid Id, string? DueDate, string? BillClosingDate);
internal sealed record PluggyCard(Guid? BillId, string? PurchaseDate, int? InstallmentNumber, int? TotalInstallments,
    string? BillForecastDate, string? BillPostDate = null, string? PaymentType = null);
internal sealed record PluggyTransaction(Guid Id, Guid AccountId, string? Date, string? Description, decimal Amount,
    string? Type, string? CurrencyCode, string? Status, string? Category, PluggyCard? CreditCardMetadata,
    string? BillForecastDate, string? OperationType = null);
