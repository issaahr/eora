using Eora.Api.Enums;
using System.Text.Json.Serialization;

namespace Eora.Api.DTOs.Account.Request;

public sealed record CreateAccountRequest(string Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<IngestionAccountKind>))]
    IngestionAccountKind Kind = IngestionAccountKind.Unclassified);
