using Eora.Api.Enums;
using System.Text.Json.Serialization;

namespace Eora.Api.DTOs.Account.Response;

public sealed record AccountResponse(int Id, string Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<IngestionAccountKind>))]
    IngestionAccountKind Kind = IngestionAccountKind.Unclassified);
