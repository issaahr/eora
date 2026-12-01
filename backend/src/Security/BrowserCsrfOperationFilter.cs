using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace HouseholdExpenseManager.Api.Security;

internal sealed class BrowserCsrfOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        string? method = context.ApiDescription.HttpMethod;
        if (method is null || !ValidateCsrfFilter.RequiresToken(method) ||
            context.ApiDescription.ActionDescriptor is not Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor)
        {
            return;
        }

        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = ValidateCsrfFilter.HeaderName,
            In = ParameterLocation.Header,
            Required = true,
            Description = "Token retornado por GET /api/session/csrf para o cookie atual.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String }
        });
    }
}
