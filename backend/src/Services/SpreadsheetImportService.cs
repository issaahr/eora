using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using HouseholdExpenseManager.Api.Adapters.Spreadsheets;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Rules;
using HouseholdExpenseManager.Api.Services.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.DataProtection;

namespace HouseholdExpenseManager.Api.Services;

/// <inheritdoc />
internal sealed class SpreadsheetImportService(SpreadsheetReader reader, IAccountService accounts,
    IValidator<SpreadsheetMapping> mappingValidator, IValidator<IngestionMovementInput> movementValidator,
    IIngestionReferenceStore references, IImportStore store, IImportService imports, IDataProtectionProvider protection)
    : ISpreadsheetImportService
{
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(30);
    private readonly ITimeLimitedDataProtector previewProtector = protection
        .CreateProtector("Eora.SpreadsheetImport.Preview.v1").ToTimeLimitedDataProtector();

    /// <inheritdoc />
    public SpreadsheetInspection Inspect(byte[] file, string extension, string? sheet)
    {
        var table = reader.Read(file, extension, sheet);
        return new(table.Sheets, table.Sheet, table.HasAccountColumn, GetLabels(table), table.Rows.Count);
    }

    /// <inheritdoc />
    public async Task<SpreadsheetPreview> PreviewAsync(byte[] file, string extension, string? sheet,
        SpreadsheetMapping mapping, CancellationToken cancellationToken)
    {
        var prepared = await PrepareAsync(file, extension, sheet, mapping, cancellationToken);
        string? token = prepared.Incomplete || prepared.Movements.Count == 0 ? null :
            previewProtector.Protect(PreviewIdentity(prepared), PreviewLifetime);
        return new(prepared.Rows, prepared.Movements.Count, token, prepared.Incomplete);
    }

    /// <inheritdoc />
    public async Task<ImportBatchDetail> ConfirmAsync(byte[] file, string extension, string? sheet,
        SpreadsheetMapping mapping, string token, CancellationToken cancellationToken)
    {
        var prepared = await PrepareAsync(file, extension, sheet, mapping, cancellationToken);
        if (prepared.Incomplete || prepared.Movements.Count == 0 || !MatchesPreview(token, prepared))
        {
            throw new ConflictException("A prévia mudou ou expirou. Gere uma nova prévia antes de confirmar.");
        }

        Guid? id = null;
        await store.InTransactionAsync(async () =>
        {
            await EnsureAccountKindsAsync(prepared.Bindings, cancellationToken);
            id = await store.FindSpreadsheetAsync(prepared.Key, cancellationToken);
            if (id is not null)
            {
                await EnsureReplayMatchesPreviewAsync(id.Value, prepared.Movements, cancellationToken);
                return;
            }

            id = await FindLegacyBatchAsync(prepared.LegacyKeys, cancellationToken);
            if (id is not null)
            {
                await EnsureReplayMatchesPreviewAsync(id.Value, prepared.Movements, cancellationToken);
                await store.SetSpreadsheetKeyAsync(id.Value, prepared.Key, cancellationToken);
                return;
            }

            Guid source = await references.CreateSourceAsync(IngestionSourceKind.SpreadsheetBatch, cancellationToken);
            foreach (var binding in prepared.Bindings)
            {
                await references.BindAccountAsync(source, AccountReference(binding.AccountId),
                    binding.AccountId, binding.Kind, cancellationToken);
            }
            id = await imports.RecordAsync(source, prepared.Movements.Select(movement => movement with { SourceRef = source })
                .ToArray(), cancellationToken);
            await store.SetSpreadsheetKeyAsync(id.Value, prepared.Key, cancellationToken);
        }, cancellationToken);

        return await imports.ProcessAsync(id!.Value, cancellationToken);
    }

    private async Task<Guid?> FindLegacyBatchAsync(IReadOnlyList<byte[]> keys, CancellationToken cancellationToken)
    {
        Guid? match = null;
        foreach (byte[] key in keys)
        {
            if (await store.FindSpreadsheetAsync(key, cancellationToken) is not Guid id) continue;
            if (match.HasValue && match != id)
            {
                throw new ConflictException("Mais de um lote anterior corresponde à planilha. Confira os lotes existentes antes de confirmar.");
            }
            match = id;
        }
        return match;
    }

    private async Task EnsureReplayMatchesPreviewAsync(Guid id, IReadOnlyList<IngestionMovementInput> movements,
        CancellationToken cancellationToken)
    {
        var batch = await store.GetBatchAsync(id, cancellationToken);
        var expected = movements.ToDictionary(movement => (movement.ExternalAccountRef, movement.ExternalMovementRef));
        const string conflict = "O lote anterior contém movimentos diferentes da prévia atual. Corrija o arquivo e gere uma nova prévia.";

        foreach (var item in batch.Items)
        {
            var stored = JsonSerializer.Deserialize<IngestionMovementInput>(item.Payload)!;
            if (expected.Remove((stored.ExternalAccountRef, stored.ExternalMovementRef), out var movement))
            {
                movement = movement with { SourceRef = batch.SourceId };
                if (movement.Card is { BillingStatus: IngestionBillingStatus.Unknown } card &&
                    stored.Card is { BillingStatus: IngestionBillingStatus.Confirmed, BillingDueDate: { } due })
                {
                    // A confirmação manual no próprio lote mantém a revisão do usuário no reenvio do arquivo.
                    movement = movement with
                    {
                        Card = card with { BillingStatus = IngestionBillingStatus.Confirmed, BillingDueDate = due }
                    };
                }

                if (movement != stored || item.Status == ImportItemStatus.Invalid)
                {
                    throw new ConflictException(conflict);
                }
            }
            else if (item.Status is not (ImportItemStatus.Imported or ImportItemStatus.AlreadyImported or ImportItemStatus.Invalid))
            {
                throw new ConflictException(conflict);
            }
        }

        if (expected.Count != 0)
        {
            throw new ConflictException(conflict);
        }
    }

    private async Task<PreparedSpreadsheet> PrepareAsync(byte[] file, string extension, string? sheet,
        SpreadsheetMapping mapping, CancellationToken cancellationToken)
    {
        if (!(await mappingValidator.ValidateAsync(mapping, cancellationToken)).IsValid)
        {
            throw new BusinessException("Confira o mapeamento e escolha um único tipo para cada conta de destino.");
        }
        var table = reader.Read(file, extension, sheet);
        if (table.Sheets.Count > 0 && table.Sheet is null)
        {
            throw new BusinessException("Selecione uma aba antes de gerar a prévia.");
        }
        var labels = GetLabels(table).ToHashSet(StringComparer.Ordinal);
        bool single = mapping.Mode == SpreadsheetMappingMode.SingleAccount;
        if (!single && (!table.HasAccountColumn || mapping.Accounts.Any(binding => !labels.Contains(binding.Label!))))
        {
            throw new BusinessException("Use os valores encontrados na coluna conta para montar o mapeamento.");
        }

        var names = (await accounts.GetAllAsync(cancellationToken)).ToDictionary(account => account.Id, account => account.Name);
        if (mapping.Accounts.Any(binding => !names.ContainsKey(binding.AccountId)))
        {
            throw new BusinessException("Uma conta de destino não está disponível no espaço atual.");
        }
        await EnsureAccountKindsAsync(mapping.Accounts, cancellationToken);
        var bindings = mapping.Accounts.ToDictionary(binding => binding.Label ?? "", StringComparer.Ordinal);
        List<SpreadsheetRowPreview> rows = [];
        List<IngestionMovementInput> movements = [];
        List<EffectiveDestination> destinations = [];
        Dictionary<int, SpreadsheetAccountMapping> usedBindings = [];
        Guid prospectiveSource = Guid.NewGuid();

        foreach (var row in table.Rows)
        {
            var binding = bindings.GetValueOrDefault(single ? "" : row.AccountLabel);
            var (movement, errors) = await ValidateMovementAsync(row, binding, prospectiveSource, cancellationToken);
            if (errors.Count == 0 && binding is not null)
            {
                movements.Add(movement);
                destinations.Add(new(row.Number, binding.AccountId, binding.Kind));
                usedBindings.TryAdd(binding.AccountId, binding);
            }

            string? warning = errors.Count != 0 ? null : movement switch
            {
                { OperationHint: IngestionOperationHint.CardBillPayment } => "Pagamento de fatura sem cobertura identificada. O lote o encaminhará para revisão.",
                { Card.BillingStatus: IngestionBillingStatus.Unknown } => "Cobrança sem vencimento confirmado. O lote a encaminhará para revisão.",
                { Card: null } when binding?.Kind == IngestionAccountKind.CreditCard => "Crédito em cartão. O lote o encaminhará para revisão.",
                _ => null
            };
            rows.Add(new(row.Number, row.Cells, errors, errors.ContainsKey(SpreadsheetReader.Amount) ? null :
                movement.Amount.ToString($"F{Transaction.AmountScale}", CultureInfo.InvariantCulture),
                binding is null ? null : names[binding.AccountId], warning));
        }

        byte[] hash = SHA256.HashData(file);
        string format = extension.ToLowerInvariant();
        byte[] key = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Hash = hash, Extension = format, table.Sheet, Destinations = destinations
        }));
        var legacyMappings = await ListLegacyMappingsAsync(mapping, table, destinations, prospectiveSource, cancellationToken);
        var legacyKeys = legacyMappings.Select(legacy => LegacyKey(hash, format, table.Sheet, legacy))
            .DistinctBy(Convert.ToBase64String).ToArray();
        return new(rows, movements, usedBindings.Values.ToArray(), key, legacyKeys, table.Incomplete);
    }

    private async Task<IReadOnlyList<SpreadsheetMapping>> ListLegacyMappingsAsync(SpreadsheetMapping mapping,
        SpreadsheetTable table, IReadOnlyList<EffectiveDestination> destinations, Guid source, CancellationToken cancellationToken)
    {
        List<SpreadsheetMapping> candidates = [mapping];
        if (!table.HasAccountColumn || destinations.Count == 0 || table.Incomplete) return candidates;

        var accepted = destinations.Select(destination => destination.Row).ToHashSet();
        var acceptedLabels = table.Rows.Where(row => accepted.Contains(row.Number)).Select(row => row.AccountLabel)
            .ToHashSet(StringComparer.Ordinal);
        if (mapping.Mode == SpreadsheetMappingMode.SingleAccount)
        {
            if (!acceptedLabels.Contains(""))
            {
                var target = mapping.Accounts[0];
                candidates.Add(new(SpreadsheetMappingMode.AccountColumn,
                    acceptedLabels.Select(label => target with { Label = label }).ToArray()));
                candidates.Add(new(SpreadsheetMappingMode.AccountColumn,
                    GetLabels(table).Select(label => target with { Label = label }).ToArray()));
            }
            return candidates;
        }

        candidates.Add(new(SpreadsheetMappingMode.AccountColumn,
            mapping.Accounts.Where(binding => acceptedLabels.Contains(binding.Label!)).ToArray()));
        if (destinations.Select(destination => (destination.AccountId, destination.Kind)).Distinct().Take(2).ToArray()
            is not [{ } common]) return candidates;

        var single = new SpreadsheetAccountMapping(null, common.AccountId, common.Kind);
        foreach (var row in table.Rows.Where(row => !accepted.Contains(row.Number)))
        {
            var (_, errors) = await ValidateMovementAsync(row, single, source, cancellationToken);
            if (errors.Count == 0) return candidates;
        }
        candidates.Add(new(SpreadsheetMappingMode.SingleAccount, [single]));
        return candidates;
    }

    private static byte[] LegacyKey(byte[] hash, string format, string? sheet, SpreadsheetMapping mapping) =>
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Hash = hash,
            Extension = format,
            Sheet = sheet,
            mapping.Mode,
            Accounts = mapping.Accounts.OrderBy(binding => binding.Label, StringComparer.Ordinal)
                .Select(binding => new { binding.Label, binding.AccountId, binding.Kind })
        }));

    private async Task<(IngestionMovementInput Movement, Dictionary<string, string> Errors)> ValidateMovementAsync(
        SpreadsheetRow row, SpreadsheetAccountMapping? binding, Guid source, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string>(row.Errors);
        var movement = PrepareMovement(row, binding, source, errors);
        var validation = await movementValidator.ValidateAsync(movement, cancellationToken);
        foreach (var failure in validation.Errors)
        {
            var field = FieldError(failure.PropertyName);
            errors.TryAdd(field.Name, field.Message);
        }
        return (movement, errors);
    }

    private static IngestionMovementInput PrepareMovement(SpreadsheetRow row, SpreadsheetAccountMapping? binding,
        Guid source, Dictionary<string, string> errors)
    {
        if (binding is null)
        {
            errors.TryAdd(SpreadsheetReader.Account, "Associe a linha a uma conta do Eora.");
        }
        bool isPayment = row.OperationHint == IngestionOperationHint.CardBillPayment;
        if (isPayment && binding is not null && row.Direction.HasValue &&
            (row.Direction == IngestionDirection.Credit) != (binding.Kind == IngestionAccountKind.CreditCard))
        {
            errors.TryAdd(SpreadsheetReader.Operation, "Use débito na conta pagadora ou crédito no cartão para pagamento de fatura.");
        }

        DateOnly? due = row.BillingDueDate;
        bool isCharge = !isPayment && binding?.Kind == IngestionAccountKind.CreditCard && row.Direction == IngestionDirection.Debit;
        if (due.HasValue && (!isCharge || due < row.MovementDate))
        {
            errors.TryAdd(SpreadsheetReader.DueDate, "Use uma data válida a partir da compra, somente em débitos de cartão.");
        }

        return new(source, binding is null ? SpreadsheetReader.Account : AccountReference(binding.AccountId),
            $"linha-{row.Number.ToString(CultureInfo.InvariantCulture)}", row.MovementDate ?? default, row.Description,
            row.Direction ?? default, row.Amount ?? default, IngestionMovementRules.LedgerCurrency,
            OperationHint: isCharge ? IngestionOperationHint.CardCharge : row.OperationHint,
            Card: isCharge ? new(due.HasValue ? IngestionBillingStatus.Confirmed : IngestionBillingStatus.Unknown,
                row.MovementDate, BillingDueDate: due) : null);
    }

    private static (string Name, string Message) FieldError(string property) => property switch
    {
        nameof(IngestionMovementInput.Description) => (SpreadsheetReader.Description,
            $"Preencha a descrição com até {Transaction.DescriptionMaxLength} caracteres válidos."),
        nameof(IngestionMovementInput.Amount) => (SpreadsheetReader.Amount, "Informe um valor positivo dentro do limite do Livro-caixa."),
        nameof(IngestionMovementInput.MovementDate) => (SpreadsheetReader.Date, "Informe uma data de movimentação válida."),
        nameof(IngestionMovementInput.Direction) => (SpreadsheetReader.Type, "Informe um tipo de movimento válido."),
        nameof(IngestionMovementInput.Card) => (SpreadsheetReader.DueDate, "Confira os dados de vencimento da fatura."),
        nameof(IngestionMovementInput.OperationHint) => (SpreadsheetReader.Operation, "Confira a operação informada."),
        _ => (SpreadsheetReader.Line, "A linha não atende ao contrato de ingestão. Confira os dados do movimento.")
    };

    private static string[] GetLabels(SpreadsheetTable table) => table.Rows
        .Where(row => !row.Errors.ContainsKey(SpreadsheetReader.Account))
        .Select(row => row.AccountLabel).Where(label => label.Length > 0)
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    private async Task EnsureAccountKindsAsync(IReadOnlyList<SpreadsheetAccountMapping> bindings, CancellationToken cancellationToken)
    {
        var requested = bindings.ToLookup(binding => binding.AccountId, binding => binding.Kind);
        var known = await store.ListAccountKindsAsync(requested.Select(group => group.Key).ToArray(), cancellationToken);
        if (known.Any(binding => !requested[binding.AccountId].Contains(binding.Kind)))
        {
            throw new ConflictException("O tipo selecionado conflita com um vínculo já confirmado para a conta. Confira o tipo da conta de destino.");
        }
    }
    private static string AccountReference(int id) => $"conta-{id.ToString(CultureInfo.InvariantCulture)}";
    private string PreviewIdentity(PreparedSpreadsheet prepared) =>
        $"{store.WorkspaceId:D}:{Convert.ToBase64String(prepared.Key)}:{Convert.ToBase64String(prepared.LegacyKeys[0])}";

    private bool MatchesPreview(string token, PreparedSpreadsheet prepared)
    {
        try
        {
            return previewProtector.Unprotect(token) == PreviewIdentity(prepared);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private sealed record PreparedSpreadsheet(IReadOnlyList<SpreadsheetRowPreview> Rows,
        IReadOnlyList<IngestionMovementInput> Movements, IReadOnlyList<SpreadsheetAccountMapping> Bindings,
        byte[] Key, IReadOnlyList<byte[]> LegacyKeys, bool Incomplete);
    private sealed record EffectiveDestination(int Row, int AccountId, IngestionAccountKind Kind);
}
