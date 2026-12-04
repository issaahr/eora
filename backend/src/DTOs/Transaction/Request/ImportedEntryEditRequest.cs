using System.Text.Json.Serialization;

namespace Eora.Api.DTOs.Transaction.Request;

public sealed record ImportedEntryEditRequest(string Description, DateOnly TransactionDate,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount);
