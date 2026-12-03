using System.Text.Json.Serialization;

namespace Eora.Api.DTOs.CategoryLimit.Request;

public sealed record CreateCategoryLimitRequest(
    int CategoryId,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount);
