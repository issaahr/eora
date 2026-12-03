using System.Text.Json.Serialization;

namespace Eora.Api.DTOs.CategoryLimit.Request;

public sealed record UpdateCategoryLimitRequest(
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount);
