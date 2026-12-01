using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<SavingsGoalStatus>))]
public enum SavingsGoalStatus
{
    Active,
    Reached,
    Overdue
}
