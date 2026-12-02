using HouseholdExpenseManager.Api.Enums;
using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.DTOs.Account.Response;

public sealed record AccountResponse(int Id, string Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<IngestionAccountKind>))]
    IngestionAccountKind Kind = IngestionAccountKind.Unclassified);
