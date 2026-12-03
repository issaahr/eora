using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace HouseholdExpenseManager.Api.Middlewares;

internal static class ApiProblems
{
    public static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "RequisiÃ§Ã£o invÃ¡lida.",
        StatusCodes.Status401Unauthorized => "AutenticaÃ§Ã£o necessÃ¡ria.",
        StatusCodes.Status403Forbidden => "Acesso negado.",
        StatusCodes.Status404NotFound => "Recurso nÃ£o encontrado.",
        StatusCodes.Status405MethodNotAllowed => "MÃ©todo nÃ£o permitido.",
        StatusCodes.Status409Conflict => "Conflito na operaÃ§Ã£o.",
        StatusCodes.Status413PayloadTooLarge => "O corpo da requisiÃ§Ã£o excede o limite.",
        StatusCodes.Status415UnsupportedMediaType => "Tipo de conteÃºdo nÃ£o suportado.",
        StatusCodes.Status429TooManyRequests => "Limite de requisiÃ§Ãµes atingido.",
        StatusCodes.Status500InternalServerError => "Erro interno do servidor.",
        _ => "NÃ£o foi possÃ­vel concluir a requisiÃ§Ã£o."
    };

    public static ProblemDetails Create(HttpContext context, int status, string? title = null, string? detail = null)
    {
        ProblemDetails problem = new() { Status = status, Title = title ?? Title(status), Detail = detail };
        Complete(context, problem);
        return problem;
    }

    public static Task WriteAsync(HttpContext context, int status, string? detail = null) =>
        Results.Problem(Create(context, status, detail: detail)).ExecuteAsync(context);

    public static void Complete(HttpContext context, ProblemDetails problem)
    {
        if (problem is ValidationProblemDetails)
        {
            problem.Title = "Confira os campos informados.";
        }

        problem.Instance ??= context.Request.Path;
        problem.Extensions["traceId"] = context.TraceIdentifier;
    }

    public static void ConfigureBindingMessages(DefaultModelBindingMessageProvider messages)
    {
        messages.SetMissingBindRequiredValueAccessor(field => $"Informe o campo {field}.");
        messages.SetMissingKeyOrValueAccessor(() => "Informe a chave e o valor.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "Informe o corpo da requisiÃ§Ã£o.");
        messages.SetValueMustNotBeNullAccessor(_ => "O campo Ã© obrigatÃ³rio.");
        messages.SetAttemptedValueIsInvalidAccessor((_, field) => $"O campo {field} Ã© invÃ¡lido.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => "O valor informado Ã© invÃ¡lido.");
        messages.SetUnknownValueIsInvalidAccessor(field => $"O campo {field} Ã© invÃ¡lido.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "O valor informado Ã© invÃ¡lido.");
        messages.SetValueIsInvalidAccessor(_ => "O valor informado Ã© invÃ¡lido.");
        messages.SetValueMustBeANumberAccessor(field => $"O campo {field} deve ser um nÃºmero.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "Informe um nÃºmero.");
    }

    public static void LocalizeBindingErrors(ModelStateDictionary modelState)
    {
        foreach (ModelStateEntry entry in modelState.Values)
        {
            for (int index = 0; index < entry.Errors.Count; index++)
            {
                if (entry.Errors[index].Exception is not null)
                {
                    entry.Errors[index] = new ModelError("O valor informado Ã© invÃ¡lido.");
                }
            }
        }
    }
}
