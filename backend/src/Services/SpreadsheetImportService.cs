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
            previewProtector.Protect(PreviewIdentity(prepared.Key), PreviewLifetime);
        return new(prepared.Rows, prepared.Movements.Count, token, prepared.Incomplete);
    }

    /// <inheritdoc />
    public async Task<ImportBatchDetail> ConfirmAsync(byte[] file, string extension, string? sheet,
        SpreadsheetMapping mapping, string token, CancellationToken cancellationToken)
    {
        var prepared = await PrepareAsync(file, extension, sheet, mapping, cancellationToken);
        if (prepared.Incomplete || prepared.Movements.Count == 0 || !MatchesPreview(token, prepared.Key))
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
                return;
            }

            id = await store.FindSpreadsheetAsync(prepared.LegacyKey, cancellationToken);
            if (id is not null)
            {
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
            var binding = bindings.GetValueOrDefault(single ? "" : ReadCell(row, SpreadsheetReader.Account));
            var errors = new Dictionary<string, string>(row.Errors);
            var movement = Translate(row, binding, prospectiveSource, errors);
            var validation = await movementValidator.ValidateAsync(movement, cancellationToken);
            foreach (var failure in validation.Errors)
            {
                if (FieldError(failure.PropertyName) is { } field)
                {
                    errors.TryAdd(field.Name, field.Message);
                }
            }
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
        var legacyManifest = new
        {
            Hash = hash,
            Extension = format,
            table.Sheet,
            mapping.Mode,
            Accounts = mapping.Accounts.OrderBy(binding => binding.Label, StringComparer.Ordinal)
                .Select(binding => new { binding.Label, binding.AccountId, binding.Kind })
        };
        byte[] legacyKey = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(legacyManifest));
        byte[] key = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Hash = hash, Extension = format, table.Sheet, Destinations = destinations
        }));
        return new(rows, movements, usedBindings.Values.ToArray(), key, legacyKey, table.Incomplete);
    }

    private static IngestionMovementInput Translate(SpreadsheetRow row, SpreadsheetAccountMapping? binding,
        Guid source, Dictionary<string, string> errors)
    {
        if (binding is null)
        {
            errors.TryAdd(SpreadsheetReader.Account, "Associe a linha a uma conta do Eora.");
        }
        if (!SpreadsheetValues.TryDate(ReadCell(row, SpreadsheetReader.Date), out DateOnly date))
        {
            errors.TryAdd(SpreadsheetReader.Date, "Informe uma data válida em DD/MM/AAAA.");
        }
        if (!SpreadsheetValues.TryAmount(ReadCell(row, SpreadsheetReader.Amount), out decimal amount))
        {
            errors.TryAdd(SpreadsheetReader.Amount, $"Informe um valor em reais com até {Transaction.AmountScale} casas decimais significativas.");
        }
        IngestionDirection? direction = SpreadsheetValues.Direction(ReadCell(row, SpreadsheetReader.Type));
        if (direction is null)
        {
            errors.TryAdd(SpreadsheetReader.Type, "Use debito ou credito.");
        }

        string operation = ReadCell(row, SpreadsheetReader.Operation);
        bool isPayment = string.Equals(operation, SpreadsheetReader.BillPayment, StringComparison.OrdinalIgnoreCase);
        if (operation.Length > 0 && !isPayment)
        {
            errors.TryAdd(SpreadsheetReader.Operation, "Use pagamento_fatura ou deixe o campo vazio.");
        }
        else if (isPayment && binding is not null && direction.HasValue &&
            (direction == IngestionDirection.Credit) != (binding.Kind == IngestionAccountKind.CreditCard))
        {
            errors.TryAdd(SpreadsheetReader.Operation, "Use débito na conta pagadora ou crédito no cartão para pagamento de fatura.");
        }

        DateOnly? due = null;
        string dueCell = ReadCell(row, SpreadsheetReader.DueDate);
        bool isCharge = !isPayment && binding?.Kind == IngestionAccountKind.CreditCard && direction == IngestionDirection.Debit;
        if (dueCell.Length > 0)
        {
            if (!isCharge || !SpreadsheetValues.TryDate(dueCell, out DateOnly parsedDue) || parsedDue < date)
            {
                errors.TryAdd(SpreadsheetReader.DueDate, "Use uma data válida a partir da compra, somente em débitos de cartão.");
            }
            else
            {
                due = parsedDue;
            }
        }

        return new(source, binding is null ? SpreadsheetReader.Account : AccountReference(binding.AccountId),
            $"linha-{row.Number.ToString(CultureInfo.InvariantCulture)}", date, ReadCell(row, SpreadsheetReader.Description),
            direction ?? default, amount, IngestionMovementRules.LedgerCurrency,
            OperationHint: isPayment ? IngestionOperationHint.CardBillPayment : isCharge ? IngestionOperationHint.CardCharge : null,
            Card: isCharge ? new(due.HasValue ? IngestionBillingStatus.Confirmed : IngestionBillingStatus.Unknown,
                date, BillingDueDate: due) : null);
    }

    private static (string Name, string Message)? FieldError(string property) => property switch
    {
        nameof(IngestionMovementInput.Description) => (SpreadsheetReader.Description,
            $"Preencha a descrição com até {Transaction.DescriptionMaxLength} caracteres válidos."),
        nameof(IngestionMovementInput.Amount) => (SpreadsheetReader.Amount, "Informe um valor positivo dentro do limite do Livro-caixa."),
        _ => null
    };

    private static string[] GetLabels(SpreadsheetTable table) => table.Rows
        .Where(row => !row.Errors.ContainsKey(SpreadsheetReader.Account))
        .Select(row => ReadCell(row, SpreadsheetReader.Account)).Where(label => label.Length > 0)
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    private static string ReadCell(SpreadsheetRow row, string field) => row.Cells.GetValueOrDefault(field) ?? "";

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
    private string PreviewIdentity(byte[] key) => $"{store.WorkspaceId:D}:{Convert.ToBase64String(key)}";

    private bool MatchesPreview(string token, byte[] key)
    {
        try
        {
            return previewProtector.Unprotect(token) == PreviewIdentity(key);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private sealed record PreparedSpreadsheet(IReadOnlyList<SpreadsheetRowPreview> Rows,
        IReadOnlyList<IngestionMovementInput> Movements, IReadOnlyList<SpreadsheetAccountMapping> Bindings,
        byte[] Key, byte[] LegacyKey, bool Incomplete);
    private sealed record EffectiveDestination(int Row, int AccountId, IngestionAccountKind Kind);
}
