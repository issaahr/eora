using System.Text.Json.Serialization;

namespace Eora.Api.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<SavingsGoalStatus>))]
public enum SavingsGoalStatus
{
    Active,
    Reached,
    Overdue
}
