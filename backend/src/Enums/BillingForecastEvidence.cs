using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<BillingForecastEvidence>))]
public enum BillingForecastEvidence { ProviderForecast = 1, StatementPostingDate, MovementDate }
