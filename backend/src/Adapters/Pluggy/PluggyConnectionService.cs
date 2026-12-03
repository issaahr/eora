using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed class PluggyConnectionService(AppDbContext database, PluggyClient client, PluggyOptions options,
    IImportStore store, IIngestionReferenceStore references, TimeProvider clock)
{
    private static readonly TimeSpan ConnectTokenLifetime = TimeSpan.FromMinutes(30);

    /// <summary>Emite um token temporário para adicionar um banco ou renovar um vínculo do espaço atual.</summary>
    /// <param name="sourceId">Identificador interno da conexão, quando for uma renovação.</param>
    /// <param name="cancellationToken">Cancelamento da requisição.</param>
    /// <returns>Token do widget e parâmetros da tentativa.</returns>
    internal async Task<PluggyConnectSession> StartAsync(Guid? sourceId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        Guid? target = null;
        if (sourceId is { } source)
        {
            target = await database.PluggyConnections.Where(connection =>
                    connection.WorkspaceId == database.WorkspaceId && connection.SourceId == source)
                .Select(connection => (Guid?)connection.ItemId).SingleOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("Conexão bancária não encontrada.");
            await client.ReadAllowedItemAsync(target.Value, cancellationToken);
        }

        var attempt = new PluggyConnectAttempt
        {
            Id = Guid.NewGuid(), WorkspaceId = database.WorkspaceId, TargetItemId = target, ExpiresAt = now.Add(ConnectTokenLifetime)
        };
        string token = await client.CreateConnectTokenAsync(target, attempt.Id, cancellationToken);
        await database.PluggyConnectAttempts.Where(entry => entry.WorkspaceId == database.WorkspaceId && entry.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
        database.PluggyConnectAttempts.Add(attempt);
        await database.SaveChangesAsync(cancellationToken);
        return new(attempt.Id, token, target, options.ConnectorIds, options.Profile == BankConnectionProfile.PluggySandbox, attempt.ExpiresAt);
    }

    /// <summary>Confere o item na Pluggy antes de vinculá-lo ou reagendar sua leitura.</summary>
    /// <param name="attemptId">Tentativa emitida para o espaço autenticado.</param>
    /// <param name="callbackItemId">Item retornado pelo widget, quando disponível.</param>
    /// <param name="cancellationToken">Cancelamento da requisição.</param>
    /// <returns>Conexão que será sincronizada pelo worker.</returns>
    internal async Task<PluggyLinkResult> CompleteAsync(Guid attemptId, Guid? callbackItemId, CancellationToken cancellationToken)
    {
        var snapshot = await ReadAttemptAsync(attemptId, tracked: false, cancellationToken);
        Guid itemId = ResolveItem(snapshot, callbackItemId);
        if (snapshot.CompletedItemId.HasValue)
        {
            return new(await FindOwnedSourceAsync(itemId, cancellationToken));
        }
        var item = await client.ReadAllowedItemAsync(itemId, cancellationToken);
        if (snapshot.TargetItemId is null && !string.Equals(item.ClientUserId, attemptId.ToString("D"), StringComparison.Ordinal))
        {
            throw new NotFoundException("Conexão bancária não encontrada para esta tentativa.");
        }
        if (PluggyWireValues.ParseItemState(item.Status) != PluggyItemState.Updated || item.ConsentExpiresAt <= clock.GetUtcNow())
        {
            throw new ConflictException("Aguarde a autorização do banco e tente concluir novamente.");
        }
        if (snapshot.TargetItemId.HasValue &&
            (item.LastUpdatedAt is not { } lastUpdate || lastUpdate <= snapshot.ExpiresAt - ConnectTokenLifetime))
        {
            throw new ConflictException("Aguarde a atualização do banco após a reconexão e tente concluir novamente.");
        }

        Dictionary<string, IngestionAccountKind> accountRefs = [];
        if (snapshot.TargetItemId is null && options.Profile == BankConnectionProfile.Pluggy &&
            await HasAnotherConnectionForBankAsync(item, cancellationToken))
        {
            await foreach (var account in client.ReadAccountsAsync(itemId, cancellationToken))
            {
                if (account.ItemId != itemId || account.Id == Guid.Empty) throw new PluggyReadException();
                var kind = PluggyWireValues.ParseAccountKind(account.Type, account.Subtype);
                string externalRef = account.Id.ToString("D");
                if (kind != IngestionAccountKind.Unclassified && !accountRefs.TryAdd(externalRef, kind) &&
                    accountRefs[externalRef] != kind)
                {
                    throw new PluggyReadException();
                }
            }
        }

        Guid source = Guid.Empty;
        try
        {
            await store.InTransactionAsync(async () =>
            {
                var current = await ReadAttemptAsync(attemptId, tracked: true, cancellationToken);
                ResolveItem(current, itemId);
                if (current.CompletedItemId.HasValue)
                {
                    source = await FindOwnedSourceAsync(itemId, cancellationToken);
                    return;
                }
                source = await LinkVerifiedItemAsync(item, current.TargetItemId is null, accountRefs, cancellationToken);
                current.CompletedItemId = itemId;
                await database.SaveChangesAsync(cancellationToken);
            }, cancellationToken);
        }
        catch (ImportWriteException)
        {
            throw new ConflictException("O vínculo mudou em outra operação. Atualize o estado e tente novamente.");
        }
        return new(source);
    }

    /// <summary>Vincula pelo CLI um item verificado do Sandbox ao espaço resolvido pelo comando.</summary>
    /// <param name="itemId">Item fictício provisionado no painel.</param>
    /// <param name="cancellationToken">Cancelamento da operação.</param>
    internal async Task LinkSandboxAsync(Guid itemId, CancellationToken cancellationToken)
    {
        if (options.Profile != BankConnectionProfile.PluggySandbox) throw new PluggyReadException();
        var item = await client.ReadAuthorizedItemAsync(itemId, clock.GetUtcNow(), cancellationToken);
        await store.InTransactionAsync(async () =>
        {
            await LinkVerifiedItemAsync(item, fromNewAttempt: false, [], cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    private async Task<Guid> LinkVerifiedItemAsync(PluggyItem item, bool fromNewAttempt,
        Dictionary<string, IngestionAccountKind> accountRefs,
        CancellationToken cancellationToken)
    {
        var connector = item.Connector!;
        var now = clock.GetUtcNow();
        var existing = await database.PluggyConnections.SingleOrDefaultAsync(entry => entry.ItemId == item.Id, cancellationToken);
        if (existing is not null)
        {
            if (existing.WorkspaceId != database.WorkspaceId)
            {
                throw new NotFoundException("Conexão bancária não encontrada.");
            }
            existing.ConnectorId = connector.Id;
            existing.BankName = DisplayName(connector);
            existing.NextAttemptAt = now;
            existing.LastSignalAt = now;
            existing.Status = PluggySyncStatus.Pending;
            return existing.SourceId;
        }

        if (fromNewAttempt && options.Profile == BankConnectionProfile.Pluggy &&
            await HasAnotherConnectionForBankAsync(item, cancellationToken))
        {
            var externalRefs = accountRefs.Keys.ToArray();
            var known = await (from link in database.IngestionAccountLinks
                               join connection in database.PluggyConnections on link.SourceId equals connection.SourceId
                               where link.WorkspaceId == database.WorkspaceId &&
                                     connection.WorkspaceId == link.WorkspaceId && connection.ConnectorId == connector.Id &&
                                     externalRefs.Contains(link.ExternalAccountRef)
                               select new { link.ExternalAccountRef, link.Kind, link.AccountId }).Distinct().ToListAsync(cancellationToken);
            var resolved = known.GroupBy(link => link.ExternalAccountRef, StringComparer.Ordinal)
                .Where(group => group.Count() == 1 && group.First().Kind == accountRefs[group.Key])
                .Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
            if (externalRefs.Length == 0 || !resolved.SetEquals(externalRefs))
            {
                throw new ConflictException("Este banco já tem uma conexão e as contas precisam ser conferidas. Use Reconectar na conexão existente.");
            }
        }

        Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, cancellationToken);
        database.PluggyConnections.Add(new PluggyConnection
        {
            ItemId = item.Id, SourceId = source, WorkspaceId = database.WorkspaceId, NextAttemptAt = now,
            ConnectorId = connector.Id, BankName = DisplayName(connector)
        });
        return source;
    }

    private Task<bool> HasAnotherConnectionForBankAsync(PluggyItem item, CancellationToken cancellationToken) =>
        database.PluggyConnections.AnyAsync(connection => connection.WorkspaceId == database.WorkspaceId &&
            connection.ItemId != item.Id && connection.ConnectorId == item.Connector!.Id, cancellationToken);

    internal static string DisplayName(PluggyConnector connector)
    {
        string name = string.IsNullOrWhiteSpace(connector.Name) ? "Conexão bancária" : connector.Name.Trim();
        return name.Length <= PluggyConnection.BankNameMaxLength ? name : name[..PluggyConnection.BankNameMaxLength];
    }

    private async Task<PluggyConnectAttempt> ReadAttemptAsync(Guid id, bool tracked, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var attempts = tracked ? database.PluggyConnectAttempts.AsTracking() : database.PluggyConnectAttempts.AsNoTracking();
        return await attempts.SingleOrDefaultAsync(attempt =>
            attempt.Id == id && attempt.WorkspaceId == database.WorkspaceId && attempt.ExpiresAt > now,
            cancellationToken) ?? throw new NotFoundException("Tentativa de conexão não encontrada ou expirada.");
    }

    private async Task<Guid> FindOwnedSourceAsync(Guid itemId, CancellationToken cancellationToken) =>
        await database.PluggyConnections.Where(entry => entry.WorkspaceId == database.WorkspaceId && entry.ItemId == itemId)
            .Select(entry => (Guid?)entry.SourceId).SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Conexão bancária não encontrada.");

    private static Guid ResolveItem(PluggyConnectAttempt attempt, Guid? callbackItemId)
    {
        Guid? expected = attempt.CompletedItemId ?? attempt.TargetItemId ?? attempt.ObservedItemId;
        if (expected.HasValue && callbackItemId.HasValue && expected != callbackItemId)
        {
            throw new ConflictException("O item retornado não corresponde à tentativa de conexão.");
        }
        return expected ?? callbackItemId ?? throw new ConflictException(
            "Aguardando a confirmação da Pluggy. Tente concluir a conexão novamente.");
    }
}

internal sealed record PluggyConnectSession(Guid AttemptId, string Token, Guid? ItemId, int[] ConnectorIds, bool Sandbox,
    DateTimeOffset ExpiresAt);
internal sealed record PluggyLinkResult(Guid SourceId);
