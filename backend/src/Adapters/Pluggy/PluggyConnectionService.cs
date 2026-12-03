using HouseholdExpenseManager.Api.Configuration;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed class PluggyConnectionService(AppDbContext database, PluggyClient client, PluggyOptions options,
    IImportStore store, IIngestionReferenceStore references, TimeProvider clock, PluggyReferenceReconciliation reconciliation)
{
    private static readonly TimeSpan ConnectTokenLifetime = TimeSpan.FromMinutes(30);

    /// <summary>Emite um token temporÃ¡rio para adicionar um banco ou renovar um vÃ­nculo do espaÃ§o atual.</summary>
    /// <param name="sourceId">Identificador interno da conexÃ£o, quando for uma renovaÃ§Ã£o.</param>
    /// <param name="cancellationToken">Cancelamento da requisiÃ§Ã£o.</param>
    /// <returns>Token do widget e parÃ¢metros da tentativa.</returns>
    internal async Task<PluggyConnectSession> StartAsync(Guid? sourceId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        Guid? target = null;
        if (sourceId is { } source)
        {
            target = await database.PluggyConnections.Where(connection =>
                    connection.WorkspaceId == database.WorkspaceId && connection.SourceId == source &&
                    (connection.Profile == options.Profile || connection.Profile == null))
                .Select(connection => (Guid?)connection.ItemId).SingleOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("ConexÃ£o bancÃ¡ria nÃ£o encontrada.");
            await client.ReadAllowedItemAsync(target.Value, cancellationToken);
        }

        var attempt = new PluggyConnectAttempt
        {
            Profile = options.Profile, Id = Guid.NewGuid(), WorkspaceId = database.WorkspaceId, TargetItemId = target, ExpiresAt = now.Add(ConnectTokenLifetime)
        };
        string token = await client.CreateConnectTokenAsync(target, attempt.Id, cancellationToken);
        await database.PluggyConnectAttempts.Where(entry => entry.WorkspaceId == database.WorkspaceId && entry.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
        database.PluggyConnectAttempts.Add(attempt);
        await database.SaveChangesAsync(cancellationToken);
        return new(attempt.Id, token, target, options.ConnectorIds, options.Profile == BankConnectionProfile.PluggySandbox, attempt.ExpiresAt);
    }

    /// <summary>Confere o item na Pluggy antes de vinculÃ¡-lo ou reagendar sua leitura.</summary>
    /// <param name="attemptId">Tentativa emitida para o espaÃ§o autenticado.</param>
    /// <param name="mappings">CorrespondÃªncias confirmadas para referÃªncias substituÃ­das.</param>
    /// <param name="institutionCode">CÃ³digo COMPE confirmado quando a origem nÃ£o identifica o banco.</param>
    /// <param name="callbackItemId">Item retornado pelo widget, quando disponÃ­vel.</param>
    /// <param name="cancellationToken">Cancelamento da requisiÃ§Ã£o.</param>
    /// <returns>ConexÃ£o que serÃ¡ sincronizada pelo worker.</returns>
    internal async Task<PluggyLinkResult> CompleteAsync(Guid attemptId, Guid? callbackItemId, CancellationToken cancellationToken, string? institutionCode = null, PluggyAccountAlias[]? mappings = null)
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
            throw new NotFoundException("ConexÃ£o bancÃ¡ria nÃ£o encontrada para esta tentativa.");
        }
        if (PluggyWireValues.ParseItemState(item.Status) != PluggyItemState.Updated || item.ConsentExpiresAt <= clock.GetUtcNow())
        {
            throw new ConflictException("Aguarde a autorizaÃ§Ã£o do banco e tente concluir novamente.");
        }
        if (snapshot.TargetItemId.HasValue &&
            (item.LastUpdatedAt is not { } lastUpdate || lastUpdate <= snapshot.ExpiresAt - ConnectTokenLifetime))
        {
            throw new ConflictException("Aguarde a atualizaÃ§Ã£o do banco apÃ³s a reconexÃ£o e tente concluir novamente.");
        }

        var institution = await IdentifyAsync(item, institutionCode, cancellationToken);
        var target = snapshot.TargetItemId.HasValue ? await database.PluggyConnections.AsNoTracking()
            .SingleAsync(c => c.ItemId == itemId && c.WorkspaceId == database.WorkspaceId, cancellationToken) : null;
        if (target != null) await PauseForReconciliationAsync(target, cancellationToken, attemptId);
        var continuity = target != null ? await reconciliation.ObserveAsync(itemId, target.ReferenceMap, mappings, cancellationToken) : null;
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
                source = await LinkVerifiedItemAsync(item, institution, current.TargetItemId.HasValue, cancellationToken);
                if (continuity != null)
                    await reconciliation.ApplyAsync(source, target!.CurrentItemId, target.ReferenceMap, continuity, cancellationToken);
                current.CompletedItemId = itemId;
                await database.SaveChangesAsync(cancellationToken);
            }, cancellationToken);
        }
        catch (ImportWriteException error) when (error.IsConcurrencyConflict)
        {
            throw new ConflictException("O vÃ­nculo mudou em outra operaÃ§Ã£o. Atualize o estado e tente novamente.");
        }
        return new(source);
    }

    /// <summary>Vincula pelo CLI um item verificado do Sandbox ao espaÃ§o resolvido pelo comando.</summary>
    /// <param name="itemId">Item fictÃ­cio provisionado no painel.</param>
    /// <param name="cancellationToken">Cancelamento da operaÃ§Ã£o.</param>
    internal async Task LinkSandboxAsync(Guid itemId, CancellationToken cancellationToken)
    {
        if (options.Profile != BankConnectionProfile.PluggySandbox) throw new PluggyReadException();
        var item = await client.ReadAuthorizedItemAsync(itemId, clock.GetUtcNow(), cancellationToken);
        var previous = await database.PluggyConnections.AsNoTracking().SingleOrDefaultAsync(c =>
            c.WorkspaceId == database.WorkspaceId && c.ItemId == itemId, cancellationToken);
        if (previous?.Profile == options.Profile && previous.InstitutionKey != null) return;
        var continuity = previous == null ? null :
            await reconciliation.ObserveAsync(itemId, previous.ReferenceMap, null, cancellationToken);
        await store.InTransactionAsync(async () =>
        {
            var source = await LinkVerifiedItemAsync(item, new(SandboxInstitutionKey(item.Connector!.Id), DisplayName(item.Connector), false), allowIdentification: true, cancellationToken);
            if (continuity != null)
                await reconciliation.ApplyAsync(source, previous!.CurrentItemId, previous.ReferenceMap, continuity, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    private static string SandboxInstitutionKey(int connectorId) => FormattableString.Invariant($"connector:{connectorId}");

    private sealed record Institution(string Key, string Name, bool Declared);

    private async Task<Institution> IdentifyAsync(PluggyItem item, string? confirmedCode, CancellationToken token)
    {
        var connector = item.Connector!;
        if (connector.IsSandbox) return new(SandboxInstitutionKey(connector.Id), DisplayName(connector), false);
        HashSet<string> codes = [];
        await foreach (var account in client.ReadAccountsAsync(item.Id, token))
        {
            if (account.ItemId != item.Id || account.Id == Guid.Empty) throw new PluggyReadException();
            var parts = account.BankData?.TransferNumber?.Split('/');
            if (parts is [var code, { Length: > 0 }, { Length: > 0 }] && ValidCode(code)) codes.Add(code);
        }
        if (codes.Count > 1)
            throw new ConflictException("As contas do item informam instituiÃ§Ãµes diferentes. Confira o item na origem.");
        bool declared = codes.Count == 0;
        if (declared && !ValidCode(confirmedCode))
            throw new ConflictException("Confirme o cÃ³digo bancÃ¡rio COMPE de trÃªs dÃ­gitos da instituiÃ§Ã£o antes de importar.");
        string bank = declared ? confirmedCode! : codes.Single();
        if (confirmedCode is not null && bank != confirmedCode)
            throw new ConflictException("O cÃ³digo informado diverge da instituiÃ§Ã£o verificada na origem.");
        return new($"compe:{bank}", options.Profile == BankConnectionProfile.MeuPluggy ? $"Banco {bank}" : DisplayName(connector), declared);
    }

    private static bool ValidCode(string? code) => code is { Length: 3 } && code.All(char.IsAsciiDigit);

    internal async Task<PluggyLinkResult> LinkPersonalAsync(PersonalBankLink request, CancellationToken token)
    {
        if (options.Profile != BankConnectionProfile.MeuPluggy) throw new NotFoundException("Perfil pessoal indisponÃ­vel.");
        var item = await client.ReadAuthorizedItemAsync(request.ItemId, clock.GetUtcNow(), token);
        var institution = await IdentifyAsync(item, request.InstitutionCode, token);
        var target = request.SourceId is null ? null : await database.PluggyConnections.AsNoTracking().SingleOrDefaultAsync(
            entry => entry.WorkspaceId == database.WorkspaceId && entry.SourceId == request.SourceId &&
                entry.Profile == options.Profile, token) ?? throw new NotFoundException("ConexÃ£o nÃ£o encontrada.");
        bool replacement = target != null && (target.CurrentItemId ?? target.ItemId) != item.Id;
        if (replacement && target!.InstitutionKey != institution.Key)
            throw new ConflictException("A instituiÃ§Ã£o difere do vÃ­nculo selecionado.");

        if (target != null && !replacement)
            await PauseForReconciliationAsync(target, token);
        var continuity = target != null
            ? await reconciliation.ObserveAsync(item.Id, replacement ? null : target.ReferenceMap, request.Mappings, token)
            : null;
        Guid source = Guid.Empty;
        await store.InTransactionAsync(async () =>
        {
            if (replacement)
            {
                var current = await database.PluggyConnections.SingleAsync(entry => entry.SourceId == target!.SourceId &&
                    entry.WorkspaceId == database.WorkspaceId, token);
                if (current.CurrentItemId != target!.CurrentItemId || current.LeaseUntil > clock.GetUtcNow())
                    throw new ConflictException("O vÃ­nculo estÃ¡ em uso. Atualize e tente novamente.");
                await reconciliation.ApplyAsync(current.SourceId, target.CurrentItemId, target.ReferenceMap, continuity!, token);
                if (await database.Set<PluggyItemAlias>().AnyAsync(alias => alias.ItemId == item.Id, token))
                    throw new ConflictException("Este item jÃ¡ pertence a um vÃ­nculo anterior.");
                database.Set<PluggyItemAlias>().Add(new() { ItemId = item.Id, SourceId = current.SourceId });
                current.CurrentItemId = item.Id;
                current.NextAttemptAt = clock.GetUtcNow();
                current.LastSignalAt = current.NextAttemptAt;
                current.Status = PluggySyncStatus.Pending;
                source = current.SourceId;
            }
            else
            {
                source = await LinkVerifiedItemAsync(item, institution, request.SourceId.HasValue, token);
                if (continuity != null) await reconciliation.ApplyAsync(source, target!.CurrentItemId, target.ReferenceMap, continuity, token);
            }
            await database.SaveChangesAsync(token);
        }, token);
        return new(source);
    }

    private async Task PauseForReconciliationAsync(PluggyConnection target, CancellationToken token, Guid? attemptId = null)
    {
        var now = clock.GetUtcNow();
        var connections = database.PluggyConnections.Where(c => c.SourceId == target.SourceId &&
            c.WorkspaceId == database.WorkspaceId && c.Profile == target.Profile && c.CurrentItemId == target.CurrentItemId &&
            c.ReferenceMap == target.ReferenceMap && (c.LeaseUntil == null || c.LeaseUntil <= now));
        if (attemptId.HasValue)
            connections = connections.Where(c => database.PluggyConnectAttempts.Any(a => a.Id == attemptId && a.CompletedItemId == null));
        var paused = await connections.ExecuteUpdateAsync(update => update.SetProperty(c => c.Status, PluggySyncStatus.AwaitingReconciliation), token);
        if (paused == 0 && attemptId.HasValue && await database.PluggyConnectAttempts.AnyAsync(
            a => a.Id == attemptId && a.CompletedItemId != null, token)) return;
        if (paused == 0) throw new ConflictException("Aguarde a leitura atual e confira o vÃ­nculo antes de reconectar.");
    }

    private async Task<Guid> LinkVerifiedItemAsync(PluggyItem item, Institution institution, bool allowIdentification,
        CancellationToken cancellationToken)
    {
        var connector = item.Connector!;
        var now = clock.GetUtcNow();
        var existing = await database.PluggyConnections.SingleOrDefaultAsync(entry => (entry.CurrentItemId ?? entry.ItemId) == item.Id, cancellationToken);
        string institutionKey = institution.Key;
        if (existing is null && await database.Set<PluggyItemAlias>().AnyAsync(alias => alias.ItemId == item.Id, cancellationToken))
            throw new ConflictException("Este item foi substituÃ­do. Confira o vÃ­nculo atual.");
        if (existing is not null && existing.WorkspaceId != database.WorkspaceId)
            throw new NotFoundException("ConexÃ£o bancÃ¡ria nÃ£o encontrada.");
        bool newItem = existing is null;
        if (await database.PluggyConnections.AnyAsync(entry => entry.WorkspaceId == database.WorkspaceId &&
            (entry.CurrentItemId ?? entry.ItemId) != item.Id && (entry.InstitutionKey == institutionKey ||
                options.Profile != BankConnectionProfile.MeuPluggy && entry.ConnectorId == connector.Id && entry.InstitutionKey != null ||
                newItem && entry.InstitutionKey == null && (entry.ConnectorId == null || entry.ConnectorId == connector.Id)),
            cancellationToken))
            throw new ConflictException("Este banco jÃ¡ tem uma origem. Use Reconectar no vÃ­nculo existente.");
        if (existing is not null)
        {
            if (existing.Profile.HasValue && existing.Profile != options.Profile ||
                !existing.Profile.HasValue && !allowIdentification ||
                existing.ConnectorId.HasValue && existing.ConnectorId != connector.Id)
            {
                throw new NotFoundException("ConexÃ£o bancÃ¡ria nÃ£o encontrada.");
            }
            if (existing.InstitutionKey != null && existing.InstitutionKey != institutionKey)
                throw new ConflictException("A instituiÃ§Ã£o da origem mudou. Confira o vÃ­nculo.");
            if (!allowIdentification && existing.InstitutionKey != null) return existing.SourceId;
            existing.InstitutionDeclared = institution.Declared;
            existing.Profile = options.Profile;
            existing.InstitutionKey = institutionKey;
            existing.ConnectorId = connector.Id;
            existing.BankName = institution.Name;
            existing.NextAttemptAt = now;
            existing.LastSignalAt = now;
            existing.Status = PluggySyncStatus.Pending;
            return existing.SourceId;
        }

        Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, cancellationToken);
        database.PluggyConnections.Add(new PluggyConnection
        {
            ItemId = item.Id, SourceId = source, WorkspaceId = database.WorkspaceId, NextAttemptAt = now,
            Profile = options.Profile, InstitutionKey = institutionKey, ConnectorId = connector.Id, BankName = institution.Name,
            InstitutionDeclared = institution.Declared
        });
        database.Set<PluggyItemAlias>().Add(new() { ItemId = item.Id, SourceId = source });
        return source;
    }

    internal static string DisplayName(PluggyConnector connector)
    {
        string name = string.IsNullOrWhiteSpace(connector.Name) ? "ConexÃ£o bancÃ¡ria" : connector.Name.Trim();
        return name.Length <= PluggyConnection.BankNameMaxLength ? name : name[..PluggyConnection.BankNameMaxLength];
    }

    private async Task<PluggyConnectAttempt> ReadAttemptAsync(Guid id, bool tracked, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var attempts = tracked ? database.PluggyConnectAttempts.AsTracking() : database.PluggyConnectAttempts.AsNoTracking();
        return await attempts.SingleOrDefaultAsync(attempt =>
            attempt.Profile == options.Profile && attempt.Id == id && attempt.WorkspaceId == database.WorkspaceId && attempt.ExpiresAt > now,
            cancellationToken) ?? throw new NotFoundException("Tentativa de conexÃ£o nÃ£o encontrada ou expirada.");
    }

    private async Task<Guid> FindOwnedSourceAsync(Guid itemId, CancellationToken cancellationToken) =>
        await database.PluggyConnections.Where(entry => entry.WorkspaceId == database.WorkspaceId && entry.ItemId == itemId)
            .Select(entry => (Guid?)entry.SourceId).SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("ConexÃ£o bancÃ¡ria nÃ£o encontrada.");

    private static Guid ResolveItem(PluggyConnectAttempt attempt, Guid? callbackItemId)
    {
        Guid? expected = attempt.CompletedItemId ?? attempt.TargetItemId ?? attempt.ObservedItemId;
        if (expected.HasValue && callbackItemId.HasValue && expected != callbackItemId)
        {
            throw new ConflictException("O item retornado nÃ£o corresponde Ã  tentativa de conexÃ£o.");
        }
        return expected ?? callbackItemId ?? throw new ConflictException(
            "Aguardando a confirmaÃ§Ã£o da Pluggy. Tente concluir a conexÃ£o novamente.");
    }
}

internal sealed record PluggyConnectSession(Guid AttemptId, string Token, Guid? ItemId, int[] ConnectorIds, bool Sandbox,
    DateTimeOffset ExpiresAt);
internal sealed record PersonalBankLink(Guid ItemId, string? InstitutionCode = null, Guid? SourceId = null,
    PluggyAccountAlias[]? Mappings = null);
internal sealed record PluggyLinkResult(Guid SourceId);
