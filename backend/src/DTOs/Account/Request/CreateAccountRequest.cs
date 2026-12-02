using HouseholdExpenseManager.Api.Enums;
using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.DTOs.Account.Request;

public sealed record CreateAccountRequest(string Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<IngestionAccountKind>))]
    IngestionAccountKind Kind = IngestionAccountKind.Unclassified);
